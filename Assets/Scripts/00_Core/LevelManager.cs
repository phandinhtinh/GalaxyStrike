using System.Collections;
using System.Collections.Generic;
using GalaxyStrike.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Quản lý dữ liệu và tiến trình 50 Màn chơi (Level System) cho GalaxyStrike.
/// Cung cấp thuật toán phân bổ độ khó lũy tiến (Difficulty Curve) và Boss Stages.
/// </summary>
public class LevelManager : MonoBehaviour
{
    private static LevelManager _instance;

    /// <summary>Xoá tham chiếu tĩnh khi vào Play Mode (tránh giữ object của phiên trước).</summary>
    public static void ResetStaticInstance()
    {
        _instance = null;
    }

    /// <summary>
    /// Singleton "lazy": ưu tiên object có sẵn trong Scene; chỉ tạo mới khi Scene
    /// chưa có LevelManager. Nhờ vậy object lazy không "thắng" object được author
    /// sẵn với currentLevel/maxLevels đúng.
    /// </summary>
    public static LevelManager Instance
    {
        get
        {
            if (_instance != null)
                return _instance;

            _instance = FindFirstObjectByType<LevelManager>();
            if (_instance == null)
            {
                GameObject obj = new GameObject("LevelManager");
                _instance = obj.AddComponent<LevelManager>();
            }
            return _instance;
        }
    }

    /// <summary>
    /// Dữ liệu mô tả 1 màn chơi: số màn, tên màn, khu vực, thưởng và danh sách Wave.
    /// Được sinh ra bằng thuật toán trong GenerateLevelData thay vì gõ tay từng màn.
    /// </summary>
    [System.Serializable]
    public class LevelData
    {
        public int levelNumber;
        public string levelTitle;
        public string zoneName;
        public int rewardCoins = 50;
        public List<EnemySpawner.WaveConfig> waves = new List<EnemySpawner.WaveConfig>();

        /// <summary>
        /// Tổng số quái của màn = cộng dồn count của tất cả wave
        /// (mỗi wave tối thiểu tính là 1 con).
        /// </summary>
        public int GetTotalEnemies()
        {
            int sum = 0;
            if (waves != null)
                foreach (var w in waves) sum += Mathf.Max(1, w.count);
            return sum;
        }

        /// <summary>
        /// Tổng HP của màn = với từng wave: số quái × HP của prefab quái đó.
        /// Prefab không có component Enemy thì coi HP = 1. Kết quả 0 thì fallback về tổng số quái.
        /// </summary>
        public int GetTotalHealth()
        {
            int sum = 0;
            if (waves != null)
            {
                foreach (var w in waves)
                {
                    int enemyHp = 1;
                    if (w.enemyPrefab != null)
                    {
                        Enemy e = w.enemyPrefab.GetComponent<Enemy>();
                        if (e != null)
                            enemyHp = Enemy.ScaledHealth(e.Health, w.healthMultiplier * Enemy.GlobalHpScale(w.formation == FormationType.Boss));
                    }
                    sum += Mathf.Max(1, w.count) * enemyHp;
                }
            }
            return sum > 0 ? sum : GetTotalEnemies();
        }
    }

    [Header("Level Progress & Save")]
    [Tooltip("Màn muốn chơi (1–50). Tắt Use Saved Progress rồi chọn màn trước khi nhấn Play để demo.")]
    [Range(1, CampaignLength)] public int currentLevel = 1;
    [Tooltip("Bật để tải tiến trình đã lưu. Tắt để chơi Current Level được chọn trong Inspector, kể cả khi đang chọn Challenge.")]
    [SerializeField] private bool useSavedProgress = true;
    [SerializeField] private int maxLevels = CampaignLength;

    // Prefab quái KHÔNG còn SerializeField: nguồn sự thật duy nhất là
    // EnemyFactory.Registry (nạp từ Resources/Prefabs theo EnemyKind).

    public const int CampaignLength = 50;
    internal const string LegacyStageKey = "GalaxyStrike_CurrentLevel";

    public static int SavedLevel => SaveManager.Instance.CampaignStage;

    /// <summary>
    /// Màn xa nhất người chơi đã mở trong chiến dịch (màn kế sau màn cao nhất đã qua).
    /// Đây là giới hạn trên của màn được phép chơi; chọn lại màn cũ không làm giảm nó.
    /// </summary>
    public static int FrontierLevel =>
        Mathf.Clamp(Mathf.Max(SavedLevel, SaveManager.Instance.HighestLevel + 1), 1, CampaignLength);

    /// <summary>
    /// Chế độ chơi được chọn ở HomeScene ("Campaign" hoặc "Challenge").
    /// Challenge dùng chung công thức sinh màn nhưng KHÔNG ghi vào tiến trình chiến dịch.
    /// </summary>
    // Gold Dungeon đi như Challenge (không ghi tiến trình, không Next Level) nhưng màn cố định.
    internal static bool ChallengeSelected => SelectedMode == "Challenge" || GoldDungeonSelected;

    internal static bool GoldDungeonSelected => SelectedMode == GalaxyStrike.Data.GoldDungeonCatalog.ModeName;

    private static string SelectedMode => PlayerPrefs.GetString("SelectedGameMode", "Campaign");

    public bool IsChallengeMode => ChallengeSelected;
    public bool IsGoldDungeon => GoldDungeonSelected;

    /// <summary>
    /// Khởi tạo LevelManager: đảm bảo Singleton, gỡ khỏi parent và giữ qua các Scene,
    /// nạp registry quái từ Resources, rồi nạp màn chiến dịch từ save (nếu bật).
    /// </summary>
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            // Tách object ra khỏi Parent (nếu có) để DontDestroyOnLoad hoạt động đúng
            transform.SetParent(null); 
            
            // Giữ lại LevelManager khi Load lại Scene (Khắc phục lỗi kẹt Level)
            DontDestroyOnLoad(gameObject);
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }

        EnsureEnemyRegistry();

        if (useSavedProgress)
        {
            currentLevel = FrontierLevel;
        }
        currentLevel = Mathf.Clamp(currentLevel, 1, maxLevels);
    }

    /// <summary>
    /// Đăng ký sự kiện SceneManager.sceneLoaded để bắt lúc chuyển Scene.
    /// </summary>
    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    /// <summary>
    /// Hủy đăng ký sự kiện sceneLoaded khi object bị disable/hủy
    /// (tránh gọi vào object đã chết và tránh đăng ký trùng).
    /// </summary>
    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    /// <summary>
    /// Challenge: mỗi lượt vào GameScene là một màn ngẫu nhiên.
    /// Chiến dịch: giữ màn đã chọn (bản đồ / Replay / Next Level), chỉ kẹp không vượt
    /// màn xa nhất đã mở. Trước đây luôn ép về màn đã lưu nên chọn màn cũ phải ghi đè save.
    /// Phải làm ở đây (không phải Awake) vì LevelManager sống qua các Scene.
    /// </summary>
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "GameScene")
            return;

        if (!useSavedProgress)
        {
            currentLevel = Mathf.Clamp(currentLevel, 1, maxLevels);
            return;
        }

        if (IsGoldDungeon)
            currentLevel = GalaxyStrike.Data.GoldDungeonCatalog.Stage(SaveManager.Instance.HighestLevel, maxLevels);
        else if (IsChallengeMode)
            currentLevel = RollChallengeLevel();
        else
            currentLevel = Mathf.Clamp(currentLevel, 1, Mathf.Min(FrontierLevel, maxLevels));
    }

    /// <summary>
    /// Đảm bảo registry của <see cref="EnemyFactory"/> đã nạp prefab từ Resources/Prefabs.
    /// Trước đây LevelManager tự giữ 9 field prefab; nay mọi chủng quái đều là
    /// <see cref="EnemyKind"/> và được tra cứu qua Factory.
    /// </summary>
    private static void EnsureEnemyRegistry()
    {
        EnemyFactory.EnsureRegistry();
    }

    /// <summary>Prefab của một chủng quái theo Factory (null nếu chưa có trong Resources).</summary>
    private static GameObject GetEnemyPrefab(EnemyKind kind)
    {
        return EnemyFactory.Registry.Get(kind);
    }

    /// <summary>
    /// Trả về dữ liệu của màn đang chơi (gọi GenerateLevelData cho currentLevel).
    /// </summary>
    public LevelData GetCurrentLevelData()
    {
        cachedLevelData = GenerateLevelData(currentLevel);
        return cachedLevelData;
    }

    private LevelData cachedLevelData;

    /// <summary>
    /// Dữ liệu màn hiện tại đã dựng lần gần nhất (không sinh lại wave). Dùng khi chỉ cần
    /// đọc thông tin màn (thưởng, tiêu đề) sau khi EnemySpawner đã dựng màn.
    /// </summary>
    public LevelData CurrentLevelData =>
        cachedLevelData != null && cachedLevelData.levelNumber == Mathf.Clamp(currentLevel, 1, maxLevels)
            ? cachedLevelData
            : GetCurrentLevelData();

    /// <summary>
    /// Thuật toán tạo dữ liệu cho bất kỳ Level nào từ 1 đến 50 với đường cong độ khó lũy tiến.
    /// </summary>
    public LevelData GenerateLevelData(int levelNum)
    {
        EnsureEnemyRegistry();
        levelNum = Mathf.Clamp(levelNum, 1, maxLevels);

        LevelData data = new LevelData();
        data.levelNumber = levelNum;

        // Phân loại Khu Vực (Zones)
        int zoneIndex = (levelNum - 1) / 10 + 1; // Zone 1 -> 5
        switch (zoneIndex)
        {
            case 1:
                data.zoneName = "Zone 1: Earth Orbit";
                break;
            case 2:
                data.zoneName = "Zone 2: Asteroid Belt";
                break;
            case 3:
                data.zoneName = "Zone 3: Deep Space";
                break;
            case 4:
                data.zoneName = "Zone 4: Alien Void";
                break;
            case 5:
                data.zoneName = "Zone 5: Mothership Core";
                break;
        }

        bool isMajorBossLevel = (levelNum % 10 == 0);
        bool isMiniBossLevel = (levelNum % 5 == 0 && !isMajorBossLevel);

        if (isMajorBossLevel)
            data.levelTitle = $"LEVEL {levelNum}: BOSS SHOWDOWN";
        else if (isMiniBossLevel)
            data.levelTitle = $"LEVEL {levelNum}: ELITE COMMANDER";
        else
            data.levelTitle = $"LEVEL {levelNum}";
        data.rewardCoins = GetRewardCoins(levelNum);

        // Tạo danh sách các Wave dựa theo tiến độ của Level
        bool bossRush = IsChallengeMode && !IsGoldDungeon;
        if (bossRush)
        {
            data.levelTitle = "CHALLENGE: BOSS RUSH";
            data.waves = BuildChallengeBossWaves(levelNum, zoneIndex);
            return data; // HP boss đã đặt riêng trong BuildChallengeBossWaves.
        }
        data.waves = BuildWavesForLevel(levelNum, zoneIndex);
        if (levelNum == 1 && !IsChallengeMode)
        {
            // Màn 1: 3 bước hướng dẫn thay cho 3 wave đầu, vẫn đủ 15 wave.
            var tutorial = BuildTutorialWaves();
            tutorial.RemoveAt(tutorial.Count - 1);
            data.waves.RemoveRange(0, tutorial.Count);
            data.waves.InsertRange(0, tutorial);
            GameObject mini = GetEnemyPrefab(EnemyKind.Enemy_MiniBoss);
            if (mini != null) data.waves[data.waves.Count - 1].enemyPrefab = mini;
        }

        // HP quái thường tăng dần theo màn: nâng cấp Damage (tới x11) không còn làm
        // các khu vực cuối trở nên quá dễ. Màn 1 = x1, màn 25 ≈ x1.7, màn 50 ≈ x2.5.
        float healthMultiplier = GetEnemyHealthMultiplier(levelNum);
        // Boss có HP gốc riêng theo zone; trước đây bị bỏ qua nên màn 2–10 gặp cùng một boss 30 HP.
        float bossMultiplier = GetBossHealthMultiplier(levelNum);
        foreach (var wave in data.waves)
            if (wave.formation != FormationType.Boss)
                wave.healthMultiplier = healthMultiplier;
            else if (Mathf.Approximately(wave.healthMultiplier, 1f)) // Mini-boss màn Elite đã có hệ số riêng.
                wave.healthMultiplier = bossMultiplier;

        return data;
    }

    /// <summary>Coin thưởng khi qua màn (gấp đôi bản cũ để theo kịp giá nâng cấp).</summary>
    public static int GetRewardCoins(int levelNum)
    {
        if (levelNum % 10 == 0) return 300 + levelNum * 20;
        if (levelNum % 5 == 0) return 160 + levelNum * 10;
        return 60 + levelNum * 4;
    }

    /// <summary>Tăng trong mỗi zone 10 màn (boss zone sau đã có HP gốc cao hơn); màn boss lớn (10, 20...) thêm x1.3.</summary>
    public static float GetBossHealthMultiplier(int levelNum)
    {
        int step = (Mathf.Max(1, levelNum) - 1) % 10;
        float multiplier = 1f + step * 0.12f;
        return levelNum % 10 == 0 ? multiplier * 1.3f : multiplier;
    }

    public static float GetEnemyHealthMultiplier(int levelNum)
    {
        return 1f + Mathf.Max(0, levelNum - 1) * 0.03f;
    }

    private static List<EnemySpawner.WaveConfig> BuildTutorialWaves()
    {
        GameObject scout = GetEnemyPrefab(EnemyKind.Enemy_Scout);
        return new List<EnemySpawner.WaveConfig>
        {
            new EnemySpawner.WaveConfig { waveName = "Movement", enemyPrefab = scout, count = 3,
                moveSpeed = 1.2f, spawnDelay = 0.15f, dropChance = 0f,
                tutorialStep = EnemySpawner.TutorialStep.Move },
            new EnemySpawner.WaveConfig { waveName = "Dodge", enemyPrefab = scout, count = 3,
                formation = FormationType.DropAnchor, moveSpeed = 1.4f, dropChance = 0f,
                tutorialStep = EnemySpawner.TutorialStep.Dodge },
            new EnemySpawner.WaveConfig { waveName = "Upgrade", enemyPrefab = scout, count = 3,
                moveSpeed = 1.3f, dropChance = 0f, tutorialStep = EnemySpawner.TutorialStep.Upgrade },
            new EnemySpawner.WaveConfig { waveName = "MiniBoss", enemyPrefab = GetEnemyPrefab(EnemyKind.Enemy_MiniBoss),
                formation = FormationType.Boss, count = 1, moveSpeed = 1f }
        };
    }

    /// <summary>
    /// Dựng danh sách Wave theo 3 nhóm của Galaxy Shooter.
    ///
    /// Nhịp độ: Warm-up (Top Cascade + Snake) → Giữa ván (Side-Flank, Pincer Cross, Drop &amp; Anchor)
    ///          → Cao trào (Bottom Ambush, Kamikaze, Warp-in) → Boss.
    /// </summary>
    private List<EnemySpawner.WaveConfig> BuildWavesForLevel(int lvl, int zone)
    {
        var waveList = new List<EnemySpawner.WaveConfig>();
        float spawnDelay = Mathf.Max(0.30f - lvl * 0.0015f, 0.16f);
        float speed = Mathf.Min(1.15f + lvl * 0.012f, 1.65f);
        float amplitude = 1.2f + zone * 0.18f;
        float frequency = 1.3f + lvl * 0.02f;

        float levelProgress = (lvl - 1f) / Mathf.Max(1f, maxLevels - 1f);
        int totalWaves = WavesPerLevel;
        int extra = zone - 1; // planet sau đông hơn một chút
        float powerUpDropChance = Mathf.Lerp(0.09f, 0.04f, levelProgress);
        int combatWaves = totalWaves - 1;

        for (int w = 1; w <= combatWaves; w++)
        {
            float phase = w / (float)combatWaves;
            bool isWarmUp = phase <= 0.25f;
            bool isMid = phase > 0.25f && phase <= 0.65f;
            EnemySpawner.WaveConfig wave;

            if (isWarmUp)
            {
                bool useSnake = w == 1 || w % 2 == 0;
                wave = MakeWave(
                    useSnake ? $"Wave {w} - Snake" : $"Wave {w} - Cascade",
                    SpawnOrigin.TopCascade,
                    useSnake ? FormationType.Snake : FormationType.Wall,
                    (useSnake ? 10 : 8) + extra,
                    spawnDelay, speed, amplitude, frequency,
                    GetEnemyByTier(zone, 1),
                    EnemyFirePattern.Single,
                    useSnake ? 0.6f : 0.35f,
                    26f);
            }
            else if (isMid)
            {
                switch (w % 4)
                {
                    case 0:
                        wave = MakeWave($"Wave {w} - Side Flank", SpawnOrigin.SideFlank, FormationType.Wall,
                            8 + extra, spawnDelay, speed, 0f, 1f, GetEnemyByTier(zone, 2),
                            EnemyFirePattern.Aimed, 0.25f, 24f);
                        break;
                    case 1:
                        wave = MakeWave($"Wave {w} - Pincer Cross", SpawnOrigin.SideFlank, FormationType.PincerCross,
                            12 + extra, spawnDelay, speed, amplitude, frequency, GetEnemyByTier(zone, 2),
                            EnemyFirePattern.Spread, 0.28f, 26f);
                        break;
                    case 2:
                        wave = MakeWave($"Wave {w} - Drop & Anchor", SpawnOrigin.TopCascade, FormationType.DropAnchor,
                            3, 0.45f, 0.95f, 0f, 1f,
                            GetEnemyPrefab(EnemyKind.Enemy_Cruiser),
                            EnemyFirePattern.RadialBloom, 0.9f, 26f);
                        break;
                    default:
                        wave = MakeWave($"Wave {w} - V-Formation", SpawnOrigin.TopCascade, FormationType.VFormation,
                            11 + extra, spawnDelay, speed, amplitude, frequency, GetEnemyByTier(zone, 2),
                            EnemyFirePattern.Spread, 0.3f, 26f);
                        break;
                }
            }
            else
            {
                switch (w % 3)
                {
                    case 0:
                        wave = MakeWave($"Wave {w} - Bottom Ambush", SpawnOrigin.BottomAmbush, FormationType.Wall,
                            8 + extra, spawnDelay, speed * 0.95f, 0f, 1f, GetEnemyByTier(zone, 2),
                            EnemyFirePattern.Aimed, 0.28f, 22f);
                        break;
                    case 1:
                        wave = MakeWave($"Wave {w} - Kamikaze", SpawnOrigin.TopCascade, FormationType.Kamikaze,
                            9 + extra, spawnDelay * 1.4f, speed, 1.2f, 2.0f, GetEnemyByTier(zone, 1),
                            EnemyFirePattern.Single, 0.2f, 24f);
                        break;
                    default:
                        wave = MakeWave($"Wave {w} - Warp In", SpawnOrigin.WarpIn, FormationType.Wall,
                            7 + extra, spawnDelay * 1.6f, speed * 0.75f, 0f, 1f, GetEnemyByTier(zone, 3),
                            EnemyFirePattern.Spiral, 0.35f, 25f);
                        break;
                }
            }

            if (w == combatWaves)
            {
                wave.formation = FormationType.PincerCross;
                wave.spawnOrigin = SpawnOrigin.SideFlank;
                wave.waveName = $"Wave {w} - Final Cross";
                wave.count = 14 + extra;
                wave.firePattern = EnemyFirePattern.Spread;
                wave.timeLimit = 0f;
            }

            wave.dropChance = powerUpDropChance;
            waveList.Add(wave);
        }

        GameObject planetBoss = GetPlanetBossPrefab(zone, lvl);
        string bossWaveName = lvl >= maxLevels
            ? $"Wave {totalWaves} - FINAL BOSS"
            : $"Wave {totalWaves} - Planet Boss";
        waveList.Add(MakeWave(
            bossWaveName,
            SpawnOrigin.TopCascade,
            FormationType.Boss,
            1,
            0.3f,
            1.0f,
            1.4f,
            0.8f,
            planetBoss != null ? planetBoss : (GetEnemyPrefab(EnemyKind.Enemy_Boss) ?? GetEnemyPrefab(EnemyKind.Enemy_MiniBoss)),
            EnemyFirePattern.RadialBloom,
            powerUpDropChance,
            0f));

        ApplyArsenalVariety(waveList, lvl, zone);

        // Màn "ELITE COMMANDER" (5, 15, 25...): trước đây chỉ đổi tên + thưởng nhiều hơn.
        // Nay có một Mini-Boss thật chen vào trước giai đoạn cao trào.
        bool isMiniBossLevel = lvl % 5 == 0 && lvl % 10 != 0;
        GameObject miniBoss = GetEnemyPrefab(EnemyKind.Enemy_MiniBoss);
        if (isMiniBossLevel && miniBoss != null)
        {
            var miniWave = MakeWave(
                "Elite Commander",
                SpawnOrigin.TopCascade,
                FormationType.Boss,
                1,
                0.3f,
                1.0f,
                1.2f,
                0.9f,
                miniBoss,
                EnemyFirePattern.FanBurst,
                Mathf.Max(powerUpDropChance, 0.5f),
                0f);
            // HP mini-boss cũng tăng theo màn (màn 5 ≈ 50 HP, màn 45 ≈ 105 HP).
            miniWave.healthMultiplier = GetEnemyHealthMultiplier(lvl) * 1.5f;
            int insertAt = Mathf.Clamp(Mathf.RoundToInt(combatWaves * 0.65f), 1, waveList.Count - 1);
            waveList[insertAt] = miniWave;
        }

        return waveList;
    }

    /// <summary>
    /// Trả về prefab Boss "hành tinh" riêng của từng Zone (Enemy_Boss_Zone01..05).
    /// Ở màn cuối của Zone 5 dùng Boss cuối (Enemy_Boss_Final).
    /// Không tìm thấy thì trả về Boss mặc định qua Factory.
    /// </summary>
    private GameObject GetPlanetBossPrefab(int zone, int level)
    {
        string prefabName;
        switch (zone)
        {
            case 1: prefabName = "Enemy_Boss_Zone01"; break;
            case 2: prefabName = "Enemy_Boss_Zone02"; break;
            case 3: prefabName = "Enemy_Boss_Zone03"; break;
            case 4: prefabName = "Enemy_Boss_Zone04"; break;
            case 5: prefabName = "Enemy_Boss_Zone05"; break;
            default: return GetEnemyPrefab(EnemyKind.Enemy_Boss);
        }

        if (zone == 5 && level >= maxLevels)
            return Resources.Load<GameObject>("Prefabs/Enemy_Boss_Final");

        // Boss theo Zone nằm ngoài enum EnemyKind (biến thể riêng của từng chiến khu),
        // nên vẫn nạp trực tiếp từ Resources; lỗi chỉ là thiếu prefab chứ không ảnh hưởng Factory.
        return Resources.Load<GameObject>("Prefabs/" + prefabName);
    }

    /// <summary>
    /// Hàm tiện ích tạo một WaveConfig từ tham số truyền vào,
    /// giúp BuildWavesForLevel viết ngắn gọn và không lặp code khởi tạo.
    /// </summary>
    private EnemySpawner.WaveConfig MakeWave(
        string name,
        SpawnOrigin origin,
        FormationType formation,
        int count,
        float spawnDelay,
        float speed,
        float amplitude,
        float frequency,
        GameObject prefab,
        EnemyFirePattern fire,
        float dropChance,
        float timeLimit,
        SpecialSpawnType special = SpecialSpawnType.None)
    {
        return new EnemySpawner.WaveConfig
        {
            waveName = name,
            spawnOrigin = origin,
            formation = formation,
            specialSpawn = special,
            count = count,
            spawnDelay = spawnDelay,
            moveSpeed = speed,
            movementAmplitude = amplitude,
            movementFrequency = frequency,
            enemyPrefab = prefab,
            firePattern = fire,
            dropChance = dropChance,
            timeLimit = timeLimit
        };
    }

    /// <summary>
    /// Đa dạng hoá kẻ địch: mỗi wave (trừ Boss) trộn thêm 1–2 loại quái khác xen kẽ trong cùng
    /// đội hình, và quái đặc biệt mở dần theo màn. Chọn theo (màn + wave) nên MANG TÍNH XÁC ĐỊNH:
    /// chơi lại cùng màn gặp đúng thứ tự quái như trước.
    /// </summary>
    private void ApplyArsenalVariety(List<EnemySpawner.WaveConfig> waves, int level, int zone)
    {
        // Quái đặc biệt mở dần theo hành tinh: mỗi vài màn có thêm một loại mới.
        var specials = new List<EnemyKind>();
        if (level >= 2) specials.Add(EnemyKind.Enemy_Swarmer);
        if (level >= 3) specials.Add(EnemyKind.Enemy_Comet);
        if (level >= 4) specials.Add(EnemyKind.Enemy_Wasp);
        if (level >= 6) specials.Add(EnemyKind.Enemy_Jelly);
        if (level >= 8) specials.Add(EnemyKind.Enemy_Manta);
        if (level >= 11) specials.Add(EnemyKind.Enemy_TwinCannon);
        if (level >= 13) specials.Add(EnemyKind.Enemy_Saucer);
        if (level >= 16) specials.Add(EnemyKind.Enemy_ShieldUnit);
        if (level >= 21) specials.Add(EnemyKind.Enemy_MissileShip);
        if (level >= 24) specials.Add(EnemyKind.Enemy_Crab);
        if (level >= 28) specials.Add(EnemyKind.Enemy_Crystal);
        if (level >= 32) specials.Add(EnemyKind.Enemy_Lava);
        if (level >= 36) specials.Add(EnemyKind.Enemy_Scorpion);
        if (level >= 42) specials.Add(EnemyKind.Enemy_Beetle);
        if (level >= 46) specials.Add(EnemyKind.Enemy_Demon);

        // Bể trộn = quái thường của zone + quái đặc biệt đã mở.
        var pool = new List<GameObject> { GetEnemyByTier(zone, 1), GetEnemyByTier(zone, 2) };
        foreach (EnemyKind kind in specials)
            pool.Add(GetEnemyPrefab(kind));
        pool.RemoveAll(p => p == null);

        // Màn đầu trộn 1 loại phụ, từ màn 10 trộn 2 loại phụ mỗi wave.
        int mixCount = level < 10 ? 1 : 2;
        for (int i = 0; i < waves.Count; i++)
        {
            var wave = waves[i];
            if (wave.formation == FormationType.Boss || wave.formation == FormationType.DropAnchor)
                continue;

            // Một số wave lấy quái đặc biệt làm loại chính (xác định theo màn + wave).
            if (specials.Count > 0 && (i + level) % 3 == 0)
            {
                GameObject main = GetEnemyPrefab(specials[(level + i / 3) % specials.Count]);
                if (main != null) wave.enemyPrefab = main;
            }

            if (i == 0 || pool.Count < 2)
                continue; // wave mở màn giữ một loại cho dễ làm quen

            var mix = new List<GameObject>(mixCount);
            for (int k = 0; mix.Count < mixCount && k < pool.Count; k++)
            {
                GameObject pick = pool[(level * 7 + i * 3 + k * 5) % pool.Count];
                if (pick != wave.enemyPrefab && !mix.Contains(pick))
                    mix.Add(pick);
            }
            wave.mixPrefabs = mix.ToArray();
        }
    }

    /// <summary>
    /// Challenge: vào trận là đánh Boss ngay. Boss của hành tinh tương ứng với màn được chọn,
    /// máu dày hơn bản chiến dịch nhiều (thử thách thật sự).
    /// </summary>
    private List<EnemySpawner.WaveConfig> BuildChallengeBossWaves(int lvl, int zone)
    {
        GameObject boss = GetPlanetBossPrefab(zone, lvl)
            ?? GetEnemyPrefab(EnemyKind.Enemy_Boss) ?? GetEnemyPrefab(EnemyKind.Enemy_MiniBoss);
        var wave = MakeWave("CHALLENGE BOSS", SpawnOrigin.TopCascade, FormationType.Boss, 1,
            0.3f, 1.0f, 1.4f, 0.8f, boss, EnemyFirePattern.RadialBloom, 0.25f, 0f);
        wave.healthMultiplier = GetBossHealthMultiplier(lvl) * ChallengeBossHealthScale;
        return new List<EnemySpawner.WaveConfig> { wave };
    }

    /// <summary>Số wave mỗi màn chiến dịch (14 wave chiến + 1 wave Boss).</summary>
    public const int WavesPerLevel = 15;
    private const float ChallengeBossHealthScale = 2.5f;

    /// <summary>
    /// Chọn prefab quái theo Zone và "tier" (mức mạnh 1..3):
    /// Zone càng cao thì cùng một tier sẽ ra quái mạnh hơn (scout → fighter → striker...).
    /// </summary>
    private GameObject GetEnemyByTier(int zone, int tier)
    {
        EnemyKind kind;
        switch (zone)
        {
            case 1: // Earth Orbit
                kind = tier == 1 ? EnemyKind.Enemy_Scout
                     : tier == 2 ? EnemyKind.Enemy_Fighter
                                 : EnemyKind.Enemy_Striker;
                break;

            case 2: // Asteroid Belt
                kind = tier == 1 ? EnemyKind.Enemy_Fighter
                     : tier == 2 ? EnemyKind.Enemy_Striker
                                 : EnemyKind.Enemy_Gunship;
                break;

            case 3: // Deep Space
                kind = tier == 1 ? EnemyKind.Enemy_Striker
                     : tier == 2 ? EnemyKind.Enemy_Gunship
                                 : EnemyKind.Enemy_Cruiser;
                break;

            case 4: // Alien Void
                kind = tier == 1 ? EnemyKind.Enemy_Gunship
                     : tier == 2 ? EnemyKind.Enemy_Cruiser
                                 : EnemyKind.Enemy_Destroyer;
                break;

            case 5: // Mothership Core
            default:
                kind = tier == 1 ? EnemyKind.Enemy_Cruiser
                     : tier == 2 ? EnemyKind.Enemy_Destroyer
                                 : EnemyKind.Enemy_Elite;
                break;
        }

        return GetEnemyPrefab(kind);
    }


    /// <summary>Lên màn kế tiếp. Đã ở màn cuối thì giữ nguyên màn cuối.</summary>
    public void AdvanceToNextLevel()
    {
        if (IsChallengeMode || currentLevel >= maxLevels)
            return;

        SetLevel(currentLevel + 1);
    }

    /// <summary>
    /// Màn ngẫu nhiên cho một lượt Challenge, chỉ trong các màn đã qua của chiến dịch
    /// (trước đây random 1..50 nên người mới có thể nhận thưởng màn 50 ngay).
    /// </summary>
    private int RollChallengeLevel()
    {
        int pool = Mathf.Clamp(SaveManager.Instance.HighestLevel, 1, maxLevels);
        int rolled = Random.Range(1, pool + 1);
        // Tránh lặp lại đúng màn vừa chơi khi có thể.
        if (rolled == currentLevel && pool > 1)
            rolled = rolled % pool + 1;
        return rolled;
    }

    /// <summary>Đã chinh phục màn cuối của chiến dịch (50) hay chưa.</summary>
    public bool IsCampaignComplete()
    {
        return !IsChallengeMode && SaveManager.Instance.HighestLevel >= maxLevels;
    }

    /// <summary>
    /// Gán màn chơi trực tiếp (ví dụ chọn màn từ bản đồ). Chiến dịch chỉ ghi save khi
    /// màn mới xa hơn mốc đã lưu: chơi lại màn cũ không kéo lùi tiến trình.
    /// </summary>
    public void SetLevel(int level)
    {
        currentLevel = Mathf.Clamp(level, 1, maxLevels);
        if (!IsChallengeMode)
            SaveManager.Instance.SaveCampaignStage(currentLevel);

        if (HUD_Panel.Instance != null)
        {
            HUD_Panel.Instance.UpdateLevelDisplay();
        }
    }

    public int CurrentLevel => currentLevel;
    public int MaxLevels => maxLevels;
}
