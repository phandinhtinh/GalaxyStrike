using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Điều khiển nhịp ra quái của một màn chơi.
///
/// Hệ thống mới chỉ dùng 3 nhóm theo thiết kế Galaxy Shooter:
///  I.  <see cref="SpawnOrigin"/>   — xuất hiện từ đỉnh / sườn / đáy / warp.
///  II. <see cref="FormationType"/> — đội hình: Snake, Wall, V, Pincer Cross, Drop &amp; Anchor, Kamikaze, Boss.
///  III.<see cref="SpecialSpawnType"/> — Carrier/Hive, Splitting, Boss Summon, Falling Hazard.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    /// <summary>
    /// Cấu hình cho MỘT wave: nguồn xuất hiện, đội hình, cơ chế đặc biệt,
    /// số lượng, tốc độ/nhịp thả, prefab quái, kiểu bắn, giới hạn thời gian và tỉ lệ rơi item.
    /// Ngoài ra còn các tooltip chi tiết cho từng field bên dưới.
    /// </summary>
    public enum TutorialStep { None, Move, Dodge, Upgrade }

    [System.Serializable]
    public class WaveConfig
    {
        public TutorialStep tutorialStep;
        public string waveName = "Wave 1";

        [Header("Nhóm I — Xuất hiện")]
        public SpawnOrigin spawnOrigin = SpawnOrigin.TopCascade;

        [Header("Nhóm II — Đội hình")]
        public FormationType formation = FormationType.Wall;

        [Header("Nhóm III — Cơ chế đặc biệt")]
        public SpecialSpawnType specialSpawn = SpecialSpawnType.None;

        [Header("Số lượng")]
        [Min(1)] public int count = 8;

        [Header("Tốc độ & nhịp")]
        [Tooltip("Thời gian giữa hai lần thả quái (giây)")]
        [Min(0.02f)] public float spawnDelay = 0.12f;
        [Tooltip("Tốc độ bay xuống")]
        [Min(0.2f)] public float moveSpeed = 2.2f;
        [Tooltip("Biên độ dao động ngang của quỹ đạo")]
        [Min(0f)] public float movementAmplitude = 1.4f;
        [Tooltip("Tần số dao động")]
        [Min(0.1f)] public float movementFrequency = 1.4f;

        [Header("Nội dung")]
        public GameObject enemyPrefab;
        [Tooltip("Loại quái trộn thêm trong cùng wave: quái thứ i dùng [enemyPrefab, mix0, mix1...][i % n]")]
        public GameObject[] mixPrefabs;
        [Tooltip("Hệ số HP của quái thường trong wave (Boss không bị ảnh hưởng)")]
        [Min(0.1f)] public float healthMultiplier = 1f;
        public EnemyFirePattern firePattern = EnemyFirePattern.Single;

        [Tooltip("Giới hạn thời gian Wave (giây). 0 = chờ dọn sạch.")]
        [Min(0f)] public float timeLimit = 0f;

        [Tooltip("Tỉ lệ rơi item khi quái chết")]
        [Range(0f, 1f)] public float dropChance = 0.2f;
    }

    [Header("Enemy Default Prefab")]
    [SerializeField] private GameObject enemyPrefab;

    [Header("Spawner Settings")]
    [SerializeField] private float delayBetweenWaves = 0.8f;
    [Tooltip("Nhân tốc độ bay xuống của quái thường (Boss không đổi)")]
    [SerializeField, Range(0.4f, 1.5f)] private float descentSpeedScale = 0.85f;
    [SerializeField] private bool autoSyncTotalEnemies = true;
    [SerializeField, Range(0f, 1f)] private float regularEnemyFireChance = 0.45f;
    [Tooltip("Tàu có máu từ ngưỡng này trở lên giữ lane trên và mở thêm chuỗi đạn.")]
    [SerializeField, Min(1)] private int highThreatHealthThreshold = 5;

    [Header("Spawn Area")]
    [SerializeField] private Vector3 spawnCenter = new Vector3(0, 2.0f, 0);
    [Tooltip("Quái xuất hiện phía trên màn hình để bay vào tự nhiên")]
    [SerializeField] private float spawnYOffset = 4f;
    [Tooltip("Nửa bề rộng vùng thả quái")]
    [SerializeField] private float spawnHalfWidth = 2.4f;

    [Header("Bottom Ambush")]
    [Tooltip("Thời gian cảnh báo đỏ trước khi quái lao lên từ đáy")]
    [SerializeField, Min(0.1f)] private float ambushWarningTime = 1.4f;


    private List<WaveConfig> waves = new List<WaveConfig>();
    private int currentWaveIndex;
    private int spawnedEnemiesInWave;

    /// <summary>Tổng số wave hiện có (lấy từ LevelManager cho màn đang chơi).</summary>
    public int WaveCount => waves.Count;

    /// <summary>Số thứ tự wave đang chạy (1-based, kẹp trong khoảng hợp lệ).</summary>
    public int CurrentWaveNumber => waves.Count == 0 ? 0 : Mathf.Min(currentWaveIndex + 1, waves.Count);

    /// <summary>Wave thứ <paramref name="index"/> (0-based) là wave boss/mini-boss.</summary>
    public bool IsBossWave(int index) =>
        index >= 0 && index < waves.Count && waves[index].formation == FormationType.Boss;

    /// <summary>Đã báo thắng màn chưa.</summary>
    public bool IsStageComplete => isVictoryTriggered;

    /// <summary>
    /// Tiến độ 0..1 của toàn màn (dùng vẽ thanh tiến độ): số wave đã xong cộng phần
    /// quái đã bị dọn trong wave hiện tại. Kẹp tối đa 0.995 để chỉ đạt 1 khi
    /// spawner xác nhận dọn sạch (tránh nhảy về 1 sớm).
    /// </summary>
    public float StageWaveProgress
    {
        get
        {
            if (waves.Count == 0) return 0f;
            if (isVictoryTriggered || currentWaveIndex >= waves.Count) return 1f;
            int remaining = Mathf.Max(0, activeEnemiesInWave - hiveMinionsAlive);
            float cleared = Mathf.Clamp01((spawnedEnemiesInWave - remaining) /
                (float)Mathf.Max(1, waves[currentWaveIndex].count));
            // Reserve the endpoint for the spawner's confirmed clear, including overlapping/minion waves.
            return Mathf.Min((currentWaveIndex + cleared) / waves.Count, 0.995f);
        }
    }
    private int activeEnemiesInWave;
    private readonly List<Enemy> aliveEnemies = new List<Enemy>(32);
    private bool isSpawningWave;
    private int totalEnemiesToKill;
    public string TutorialHint { get; private set; }
    public float HintVisibleUntil { get; private set; }
    private bool isVictoryTriggered;

    private Enemy vLeader;
    private bool vLeaderBroken;

    /// <summary>
    /// Đăng ký các sự kiện vòng đời của Enemy:
    /// - OnEnemyDied: biết quái đã bị hạ (để trừ bộ đếm và xử lý chữ V).
    /// - HiveSpawned và SplitChildSpawned: theo dõi các quái con.
    /// </summary>
    private void OnEnable()
    {
        Enemy.OnEnemyDied += HandleEnemyDied;
        Enemy.SplitChildSpawned += TrackSplitChild;
        Enemy.HiveSpawned += HandleHiveSpawn;
    }

    /// <summary>
    /// Hủy đăng ký sự kiện khi spawner bị tắt/hủy (tránh rò rỉ và callback vào object đã chết).
    /// </summary>
    private void OnDisable()
    {
        Enemy.OnEnemyDied -= HandleEnemyDied;
        Enemy.SplitChildSpawned -= TrackSplitChild;
        Enemy.HiveSpawned -= HandleHiveSpawn;
    }

    /// <summary>
    /// Khởi tạo màn: lấy danh sách wave theo LevelManager (nếu có), tính tổng quái,
    /// đồng bộ tổng HP/số quái sang GameManager rồi bắt đầu vòng lặp wave.
    /// </summary>
    private void Start()
    {
        isVictoryTriggered = false;
        aliveEnemies.Clear();

        // Dựng dữ liệu màn một lần (GetCurrentLevelData sinh lại toàn bộ wave mỗi lần gọi).
        LevelManager.LevelData levelData = LevelManager.Instance != null
            ? LevelManager.Instance.GetCurrentLevelData()
            : null;
        if (levelData?.waves != null && levelData.waves.Count > 0)
            waves = levelData.waves;

        totalEnemiesToKill = CalculateTotalEnemies();

        if (autoSyncTotalEnemies && GameManager.Instance != null)
        {
            int totalHp = levelData != null ? levelData.GetTotalHealth() : totalEnemiesToKill;
            GameManager.Instance.InitializeLevel(totalHp, totalEnemiesToKill);
        }

        StartCoroutine(WaveLoopRoutine());
    }

    private static string IntroSubtitle()
    {
        LevelManager levels = LevelManager.Instance;
        if (levels == null)
            return string.Empty;
        return levels.IsGoldDungeon ? "GOLD DUNGEON" : levels.IsChallengeMode ? "CHALLENGE" : $"STAGE {levels.CurrentLevel:00}";
    }

    /// <summary>
    /// Cộng dồn count của mọi wave (mỗi wave tối thiểu 1 con) để ra tổng quái CẦN HẠ.
    /// </summary>
    private int CalculateTotalEnemies()
    {
        int sum = 0;
        for (int i = 0; i < waves.Count; i++)
            sum += Mathf.Max(1, waves[i].count);
        return sum;
    }

    // =====================================================================
    // VÒNG LẶP WAVE
    // =====================================================================

    /// <summary>
    /// Coroutine duyệt các wave theo thứ tự: spawn wave -> chờ dọn sạch (hoặc hết
    /// timeLimit) -> dọn quái thừa -> nghỉ delayBetweenWaves -> wave kế tiếp.
    /// Dừng hẳn khi màn đã thắng hoặc hết wave.
    /// </summary>
    private IEnumerator WaveLoopRoutine()
    {
        currentWaveIndex = 0;

        // READY / GO! trước wave đầu; chờ chữ GO! bật lên rồi mới thả quái.
        float introDelay = BattleIntroFx.Play(IntroSubtitle());
        if (introDelay > 0f)
            yield return new WaitForSeconds(introDelay);

        while (!isVictoryTriggered)
        {
            if (GameManager.Instance != null && GameManager.Instance.IsLevelCompleted())
                yield break;
            if (currentWaveIndex >= waves.Count)
                yield break;

            WaveConfig wave = waves[currentWaveIndex];

            yield return StartCoroutine(SpawnWaveRoutine(wave));

            // Clear-screen sớm thì sang Wave mới ngay; hết timeLimit thì Wave sau ập vào.
            if (wave.timeLimit > 0f)
            {
                float elapsedLimit = 0f;
                while (!isVictoryTriggered && !IsWaveCleared())
                {
                    elapsedLimit += Time.deltaTime;
                    if (elapsedLimit >= wave.timeLimit)
                        break;
                    yield return null;
                }
            }
            else
            {
                yield return new WaitUntil(() => IsWaveCleared() || isVictoryTriggered);
            }

            if (isVictoryTriggered)
                yield break;

            ClearRemainingEnemies();

            if (wave.formation == FormationType.Boss)
                AudioManager.Play(SfxCue.BossExplode);

            // Hạ Boss giữa màn (Mini-Boss) -> trả lại nhạc nền thường cho các wave còn lại.
            if (wave.formation == FormationType.Boss && currentWaveIndex < waves.Count - 1)
                AudioManager.OnBossDefeated();

            if (currentWaveIndex == waves.Count - 1)
            {
                isVictoryTriggered = true;
                if (GameManager.Instance != null) GameManager.Instance.OnLevelCleared();
                yield break;
            }
            currentWaveIndex++;
            spawnedEnemiesInWave = 0;
            yield return new WaitForSeconds(delayBetweenWaves);
        }
    }

    /// <summary>
    /// Wave đã dọn sạch chưa: spawner đã thả hết VÀ không còn quái chính nào sống.
    /// </summary>
    private bool IsWaveCleared() => !isSpawningWave && activeEnemiesInWave <= 0;

    // =====================================================================
    // SINH WAVE
    // =====================================================================

    /// <summary>
    /// Thả toàn bộ quái của một wave: reset bộ đếm, hiện cảnh báo (với Bottom Ambush
    /// không phải quái khủng), xử lý riêng Pincer Cross, còn lại thả tuần tự
    /// từng con với khoảng nghỉ ngẫu nhiên ±20% quanh spawnDelay.
    /// </summary>
    private IEnumerator SpawnWaveRoutine(WaveConfig wave)
    {
        spawnedEnemiesInWave = 0;
        isSpawningWave = true;
        activeEnemiesInWave = 0;
        vLeader = null;
        vLeaderBroken = false;

        GameObject prefab = wave.enemyPrefab != null ? wave.enemyPrefab : enemyPrefab;
        int count = Mathf.Max(1, wave.count);

        if (wave.tutorialStep == TutorialStep.Move)
            ShowTutorialHint("Drag to move");
        else if (wave.tutorialStep == TutorialStep.Upgrade)
        {
            Camera camera = Camera.main;
            GameObject pickup = Resources.Load<GameObject>("Prefabs/PowerUp_Bullet");
            if (camera != null && pickup != null)
            {
                Vector3 position = camera.ViewportToWorldPoint(new Vector3(0.5f, 0.65f, Mathf.Abs(camera.transform.position.z)));
                Instantiate(pickup, position, Quaternion.identity);
                ShowTutorialHint("Pick up power-ups to upgrade your guns");
            }
        }

        // Cảnh báo trước cho đòn phục kích từ đáy.
        bool isHighThreat = IsHighThreatPrefab(prefab, wave.formation == FormationType.Boss);
        if (wave.spawnOrigin == SpawnOrigin.BottomAmbush && !isHighThreat)
        {
            float columnX = spawnCenter.x + Random.Range(-spawnHalfWidth * 0.7f, spawnHalfWidth * 0.7f);
            AmbushWarning.Create(
                new Vector3(columnX, GetBottomSpawnY(), 0f),
                ambushWarningTime,
                spawnHalfWidth * 0.5f);

            yield return new WaitForSeconds(ambushWarningTime);
        }

        // Pincer Cross: hai nửa Wave xuất phát cùng lúc từ 2 góc.
        if (wave.formation == FormationType.PincerCross)
        {
            yield return StartCoroutine(SpawnPincerCrossRoutine(wave, prefab, count));
            isSpawningWave = false;
            yield break;
        }

        for (int i = 0; i < count; i++)
        {
            if (isVictoryTriggered || (GameManager.Instance != null && GameManager.Instance.IsLevelCompleted()))
            {
                isSpawningWave = false;
                yield break;
            }

            SpawnSingle(wave, prefab, i, count, 0f);

            yield return new WaitForSeconds(wave.spawnDelay * Random.Range(0.8f, 1.2f));
        }

        isSpawningWave = false;
    }

    /// <summary>
    /// Thả wave Pincer Cross: chia quái thành 2 nửa, mỗi lần thả 1 con từ trái và
    /// 1 con từ phải đối xứng, tạo hình chữ X cắt nhau giữa màn.
    /// </summary>
    private IEnumerator SpawnPincerCrossRoutine(WaveConfig wave, GameObject prefab, int count)
    {
        int perSide = Mathf.Max(1, count / 2);

        for (int i = 0; i < perSide; i++)
        {
            if (isVictoryTriggered)
                yield break;

            // Trái -> bay chéo sang phải (+1). Phải -> bay chéo sang trái (-1).
            SpawnSingle(wave, prefab, i, perSide, -1f);
            SpawnSingle(wave, prefab, i, perSide, +1f);

            yield return new WaitForSeconds(wave.spawnDelay * Random.Range(0.8f, 1.2f));
        }
    }

    /// <summary>Sinh một con quái theo cấu hình Wave và vị trí chỉ định.</summary>
    private void SpawnSingle(WaveConfig wave, GameObject prefab, int index, int total, float pincerSide)
    {
        bool isBoss = wave.formation == FormationType.Boss;
        if (!isBoss && wave.mixPrefabs != null && wave.mixPrefabs.Length > 0)
        {
            int slot = index % (wave.mixPrefabs.Length + 1);
            if (slot > 0 && wave.mixPrefabs[slot - 1] != null)
                prefab = wave.mixPrefabs[slot - 1];
        }
        if (prefab == null)
            return;

        bool isHighThreat = IsHighThreatPrefab(prefab, isBoss);
        bool moveSpawnToTop = isHighThreat && wave.spawnOrigin == SpawnOrigin.BottomAmbush;
        Vector3 spawnPos = ResolveSpawnPosition(wave, index, total, pincerSide, moveSpawnToTop);
        Vector3 anchor = ResolveAnchor(wave, index, total, spawnPos);

        // PATTERN: Factory — mọi chỗ tạo quái đi qua 1 cửa duy nhất.
        Enemy enemy = EnemyFactory.Create(prefab, spawnPos);
        if (enemy == null)
            return;

        // Boss vào sân: còi báo động + đổi sang nhạc Boss (chỉ con đầu tiên của wave).
        if (isBoss && index == 0)
            AudioManager.OnBossIncoming();

        bool isLeader = wave.formation == FormationType.VFormation && index == 0;

        enemy.Initialize(
            moveSpawnToTop ? SpawnOrigin.TopCascade : wave.spawnOrigin,
            wave.formation,
            wave.specialSpawn,
            spawnPos,
            anchor,
            isBoss ? wave.moveSpeed : wave.moveSpeed * descentSpeedScale,
            wave.movementAmplitude,
            wave.movementFrequency,
            index,
            isLeader,
            ResolvePlayerTarget());

        // Quái càng về sau càng trâu. Boss khu vực giữ hệ số 1 (đã có HP riêng theo zone),
        // Mini-Boss giữa màn có hệ số riêng do LevelManager đặt.
        if (!Mathf.Approximately(wave.healthMultiplier, 1f))
            enemy.ApplyHealthMultiplier(wave.healthMultiplier);

        // Chữ V: xác định cánh ngay lúc spawn (trái/phải so với tâm).
        if (wave.formation == FormationType.VFormation)
        {
            enemy.SetVWingSide(anchor.x - spawnCenter.x);
        }

        // Hướng bay ngang cho sườn / pincer.
        enemy.SetFlankDirection(pincerSide != 0f ? pincerSide : (anchor.x < spawnCenter.x ? 1f : -1f));

        if (wave.formation == FormationType.Kamikaze)
            enemy.SetKamikazeOrbitTime(1.2f + index * 0.12f);

        // Préfab quái con cho cơ chế đặc biệt.
        if (wave.specialSpawn == SpecialSpawnType.CarrierHive ||
            wave.specialSpawn == SpecialSpawnType.Splitting)
        {
            enemy.SetMinionPrefab(enemyPrefab, 3);
        }

        enemy.SetStaysInUpperLane(isHighThreat);
        float fireChance = regularEnemyFireChance;
        if (wave.tutorialStep == TutorialStep.Move) fireChance = 0f;
        if (wave.tutorialStep == TutorialStep.Dodge) fireChance = 1f;
        enemy.ConfigureFormationShooting(isHighThreat, fireChance);
        enemy.SetFirePattern(wave.firePattern);
        enemy.SetDropChance(wave.dropChance);

        if (isLeader)
            vLeader = enemy;

        activeEnemiesInWave++;
        spawnedEnemiesInWave++;
        aliveEnemies.Add(enemy);
    }

    // =====================================================================
    // VỊ TRÍ XUẤT HIỆN & ĐIỂM NEO
    // =====================================================================

    /// <summary>
    /// Quái này có phải "mối đe dọa cao" không: Boss hoặc có HP gốc ≥ highThreatHealthThreshold.
    /// Quái đe dọa cao luôn được bắn, bay làn trên và không phục kích từ đáy.
    /// </summary>
    private bool IsHighThreatPrefab(GameObject prefab, bool isBoss)
    {
        if (isBoss)
            return true;

        Enemy enemyStats = prefab != null ? prefab.GetComponent<Enemy>() : null;
        return enemyStats != null && enemyStats.BaseHealth >= highThreatHealthThreshold;
    }

    /// <summary>
    /// Tính vị trí xuất hiện của từng con theo SpawnOrigin:
    /// - TopCascade: rơi từ trên đỉnh, dàn đều ngang (hoặc forceTop = chuyển quái khủng về đỉnh).
    /// - SideFlank: từ 2 mép trái/phải màn hình, độ cao giảm dần theo index.
    /// - BottomAmbush: từ dưới đáy màn lao lên.
    /// - WarpIn: hiện ra dần trong vùng gần giữa màn.
    /// </summary>
    private Vector3 ResolveSpawnPosition(WaveConfig wave, int index, int total, float pincerSide, bool forceTop = false)
    {
        float camHalfWidth = GetCameraHalfWidth();
        float halfWidth = Mathf.Min(spawnHalfWidth, camHalfWidth - 0.5f);

        if (forceTop)
        {
            float t = total > 1 ? index / (float)(total - 1) : 0.5f;
            float x = spawnCenter.x + Mathf.Lerp(-halfWidth, halfWidth, t);
            return new Vector3(x, spawnCenter.y + spawnYOffset, 0f);
        }

        switch (wave.spawnOrigin)
        {
            case SpawnOrigin.SideFlank:
                {
                    bool fromLeft = pincerSide <= 0f;
                    float x = spawnCenter.x + (fromLeft ? -(camHalfWidth + 0.7f) : (camHalfWidth + 0.7f));
                    float t = total > 1 ? index / (float)(total - 1) : 0f;
                    float y = spawnCenter.y + Mathf.Lerp(2.8f, 0.2f, t);
                    return new Vector3(x, y, 0f);
                }

            case SpawnOrigin.BottomAmbush:
                {
                    float t = total > 1 ? index / (float)(total - 1) : 0.5f;
                    float x = spawnCenter.x + Mathf.Lerp(-halfWidth * 0.7f, halfWidth * 0.7f, t);
                    return new Vector3(x, GetBottomSpawnY(), 0f);
                }

            case SpawnOrigin.WarpIn:
                {
                    float t = total > 1 ? index / (float)(total - 1) : 0.5f;
                    float x = spawnCenter.x + Mathf.Lerp(-halfWidth * 0.7f, halfWidth * 0.7f, t);
                    float y = spawnCenter.y + Mathf.Lerp(2.6f, -0.6f, t);
                    return new Vector3(x, y, 0f);
                }

            case SpawnOrigin.TopCascade:
            default:
                {
                    float t = total > 1 ? index / (float)(total - 1) : 0.5f;
                    float x = spawnCenter.x + Mathf.Lerp(-halfWidth, halfWidth, t);
                    float y = spawnCenter.y + spawnYOffset;
                    return new Vector3(x, y, 0f);
                }
        }
    }

    /// <summary>Điểm neo (dùng cho đội hình và trụ pháo).</summary>
    private Vector3 ResolveAnchor(WaveConfig wave, int index, int total, Vector3 spawnPos)
    {
        float camHalfWidth = GetCameraHalfWidth();
        float halfWidth = Mathf.Min(spawnHalfWidth, camHalfWidth - 0.5f);

        switch (wave.formation)
        {
            case FormationType.Snake:
                // Neo đầu rắn. Đuôi (index lớn) nằm cao hơn -> bay vào sau, đúng hình rắn bò.
                return new Vector3(spawnCenter.x, spawnCenter.y + 2.2f, 0f);

            case FormationType.Wall:
                {
                    float t = total > 1 ? index / (float)(total - 1) : 0.5f;
                    float x = spawnCenter.x + Mathf.Lerp(-halfWidth, halfWidth, t);
                    return new Vector3(x, spawnCenter.y + 2.4f, 0f);
                }

            case FormationType.VFormation:
                {
                    int wing = index / 2;
                    int side = index % 2 == 1 ? 1 : -1;
                    float x = spawnCenter.x + side * wing * 0.95f;
                    float y = spawnCenter.y + 2.4f - wing * 0.75f;
                    return new Vector3(x, y, 0f);
                }

            case FormationType.DropAnchor:
                {
                    float t = total > 1 ? index / (float)(total - 1) : 0.5f;
                    float x = spawnCenter.x + Mathf.Lerp(-halfWidth * 0.6f, halfWidth * 0.6f, t);
                    return new Vector3(x, spawnCenter.y + 1f, 0f);
                }

            case FormationType.Kamikaze:
                {
                    float t = total > 1 ? index / (float)(total - 1) : 0.5f;
                    float x = spawnCenter.x + Mathf.Lerp(-halfWidth * 0.8f, halfWidth * 0.8f, t);
                    return new Vector3(x, spawnCenter.y + 2.6f, 0f);
                }

            case FormationType.Boss:
                return new Vector3(spawnCenter.x, spawnCenter.y + 2.6f, 0f);

            default:
                return new Vector3(spawnPos.x, spawnCenter.y + 2.4f, 0f);
        }
    }

    /// <summary>
    /// Tính nửa chiều ngang màn hình (đơn vị world) theo camera orthographic,
    /// để spawner biết quái vào/ra đúng mép. Không có camera thì dùng giá trị 2.8 mặc định.
    /// </summary>
    private float GetCameraHalfWidth()
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic)
            return 2.8f;

        float aspect = cam.aspect > 0.01f ? cam.aspect : (9f / 16f);
        return cam.orthographicSize * aspect;
    }

    /// <summary>
    /// Độ cao world ứng với mép DƯỚI màn hình (hơi thấp hơn một chút)
    /// để quái Bottom Ambush xuất phát ngoài khung hình.
    /// </summary>
    private float GetBottomSpawnY()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return -6.2f;

        return cam.ViewportToWorldPoint(new Vector3(0.5f, -0.06f, Mathf.Abs(cam.transform.position.z))).y;
    }

    /// <summary>
    /// Tìm Transform của player (tag "Player") để truyền cho quái làm mục tiêu ngắm bắn.
    /// </summary>
    private Transform ResolvePlayerTarget()
    {
        // Dùng instance đã cache thay vì FindGameObjectWithTag mỗi lần spawn quái.
        PlayerController player = PlayerController.Instance;
        return player != null ? player.transform : null;
    }

    // =====================================================================
    // SỰ KIỆN
    // =====================================================================

    /// <summary>
    /// Xử lý khi một con quái bị hạ (rời màn hoặc chết): giảm bộ đếm quái trong wave,
    /// tách biệt quái con (không tính vào tiến trình màn), cho chữ V vỡ nếu leader chết,
    /// để vòng lặp wave quyết định lúc chuyển đợt hoặc thắng màn.
    /// </summary>
    private void HandleEnemyDied(Enemy enemy)
    {
        if (enemy == null)
            return;

        if (!aliveEnemies.Remove(enemy))
            return;

        // Quái con (Hive/Carrier) chỉ giảm biến đếm riêng, KHÔNG cộng vào tiến trình màn.
        if (hiveMinions.Remove(enemy))
        {
            hiveMinionsAlive = Mathf.Max(0, hiveMinionsAlive - 1);
            activeEnemiesInWave = Mathf.Max(0, activeEnemiesInWave - 1);
            return;
        }

        activeEnemiesInWave = Mathf.Max(0, activeEnemiesInWave - 1);

        // V-Formation: leader chết -> hai cánh tỏa ra mép màn hình.
        if (enemy.IsVLeader && !vLeaderBroken)
        {
            vLeaderBroken = true;
            for (int i = 0; i < aliveEnemies.Count; i++)
            {
                if (aliveEnemies[i] != null && aliveEnemies[i].Formation == FormationType.VFormation)
                    aliveEnemies[i].BreakVFormation();
            }
        }
    }

    private void ShowTutorialHint(string message)
    {
        TutorialHint = message;
        HintVisibleUntil = Time.time + 3f;
    }

    private void TrackSplitChild(Enemy parent, Enemy child)
    {
        if (aliveEnemies.Contains(parent)) TrackMinion(child);
    }

    private void TrackMinion(Enemy child)
    {
        child.ExcludeFromStageHp();
        hiveMinionsAlive++;
        hiveMinions.Add(child);
        activeEnemiesInWave++;
        aliveEnemies.Add(child);
    }

    /// <summary>Carrier/Hive phóng tàu con: tạo ngay tại vị trí tàu mẹ (không tính vào Wave).</summary>
    private void HandleHiveSpawn(Enemy carrier, GameObject minion)
    {
        if (carrier == null || minion == null || isVictoryTriggered)
            return;

        for (int i = 0; i < 2; i++)
        {
            Vector3 offset = new Vector3((i == 0 ? -0.55f : 0.55f), -0.15f, 0f);
            Vector3 spawnPos = carrier.transform.position + offset;

            // PATTERN: Factory — quái con cũng đi qua EnemyFactory.
            Enemy e = EnemyFactory.Create(minion, spawnPos);
            if (e == null)
                continue;

            e.Initialize(
                SpawnOrigin.TopCascade,
                FormationType.Kamikaze,
                SpecialSpawnType.None,
                spawnPos,
                spawnPos,
                2.4f, 0.6f, 2.2f, i, false, ResolvePlayerTarget());

            e.ConfigureFormationShooting(false, 0.3f);
            e.SetFirePattern(EnemyFirePattern.Single);
            e.SetMinionPrefab(null);

            // Quái con KHÔNG tính vào tiến trình màn (đã có tàu mẹ trong tổng số).
            // Chỉ đếm riêng để Wave biết còn quái trên màn khi kết thúc.
            TrackMinion(e);
        }
    }

    private int hiveMinionsAlive;

    /// <summary>Danh sách quái CON do tàu mẹ phóng ra (đếm riêng, không vào tiến trình màn).</summary>
    private readonly List<Enemy> hiveMinions = new List<Enemy>(16);

    /// <summary>
    /// Dọn các quái còn sống khi hết thời gian wave và reset bộ đếm.
    /// Việc dọn wave không cấp kill hoặc XP.
    /// </summary>
    private void ClearRemainingEnemies()
    {
        for (int i = 0; i < aliveEnemies.Count; i++)
        {
            if (aliveEnemies[i] != null)
                aliveEnemies[i].Despawn();
        }

        aliveEnemies.Clear();
        hiveMinions.Clear();
        hiveMinionsAlive = 0;
        activeEnemiesInWave = 0;
    }
}
