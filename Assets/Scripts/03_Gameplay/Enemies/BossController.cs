using System.Collections;
using UnityEngine;

/// <summary>
/// Gắn script này lên prefab Enemy_Boss (và Enemy_MiniBoss nếu muốn).
/// EnemySpawner phải đặt Wave của Boss thành BossPattern.
/// </summary>
public class BossController : MonoBehaviour
{
    /// <summary>Đòn đặc trưng của từng boss. Auto = chọn theo tên prefab (Zone01..05, Final).</summary>
    public enum BossStyle { Auto, None, Sweeper, Dasher, Summoner, LaserSweep, Warper, Final }

    [Header("Signature attack")]
    [SerializeField] private BossStyle style = BossStyle.Auto;
    [Tooltip("Giây giữa hai đòn đặc trưng ở phase 1 (phase sau nhanh hơn theo hệ số phase)")]
    [SerializeField] private float specialCooldown = 6f;

    private const string MinionResource = "Prefabs/Enemy_Scout";
    private static GameObject minionPrefab;

    private BossStyle activeStyle;
    private float specialTimer;
    private Coroutine specialRoutine;
    // Đòn đặc biệt tự điều khiển vị trí: tạm dừng dao động ngang.
    private bool specialMovement;
    private Vector3 baseScale;

    [Header("Horizontal movement")]
    [SerializeField] private float horizontalAmplitude = 1.5f;
    [SerializeField] private float horizontalFrequency = 0.8f;
    [SerializeField] private float verticalAmplitude = 0.25f;

    [Header("Phase thresholds (HP ratio)")]
    [Range(0.1f, 0.9f)] [SerializeField] private float phase2Threshold = 0.6f;
    [Range(0.05f, 0.8f)] [SerializeField] private float phase3Threshold = 0.25f;
    [SerializeField] private float phase2Multiplier = 1.35f;
    [SerializeField] private float phase3Multiplier = 1.8f;

    private Enemy enemy;
    private Vector3 baseLocalPosition;
    private bool movementInitialized;
    private int currentPhase;
    // Thời gian dao động tính từ lúc Boss vào vị trí (không dùng Time.time tuyệt đối,
    // nếu không Boss sẽ "giật" ngang ngay khi vừa vào xong).
    private float swayTime;

    [Header("Entry")]
    [Tooltip("Boss chui xuống từ trên trong khoảng thời gian này trước khi bắt đầu dao động")]
    [SerializeField] private float entryDuration = 1.6f;
    [SerializeField] private float entryTargetY = 2.2f;

    private float entryTimer;
    private float entryStartY;
    private float currentEntryTargetY;
    private bool hasEntered;

    private void Awake()
    {
        // Cache Enemy để Update không phải GetComponent mỗi frame.
        enemy = GetComponent<Enemy>();
        baseScale = transform.localScale;

        // Đặt trạng thái ban đầu: chưa vào màn, chưa bay (movement chưa init).
        entryTimer = 0f;
        entryStartY = transform.position.y;
        currentEntryTargetY = entryTargetY;
        hasEntered = false;
        movementInitialized = false;
    }

    /// <summary>
    /// Bắt đầu pha "chui xuống": ghi vị trí xuất phát (spawnPosition.y), tính đích
    /// an toàn trong khung hình và reset bộ đếm/phase để Boss vào màn từ đầu.
    /// Được Enemy.Initialize gọi khi tạo Boss.
    /// </summary>
    public void BeginEntry(Vector3 spawnPosition)
    {
        entryStartY = spawnPosition.y;
        currentEntryTargetY = GetSafeEntryTargetY();
        entryTimer = 0f;
        hasEntered = false;
        movementInitialized = false;
        currentPhase = 0;
        activeStyle = ResolveStyle();
    }

    private void OnDisable()
    {
        // Boss chết / trả về pool giữa đòn: dọn trạng thái để lần ra sân sau sạch sẽ.
        if (specialRoutine != null)
            StopCoroutine(specialRoutine);
        specialRoutine = null;
        specialMovement = false;
        if (baseScale != Vector3.zero)
            transform.localScale = baseScale;
        if (enemy != null)
            enemy.SuppressVolleys = false;
    }

    private BossStyle ResolveStyle()
    {
        if (style != BossStyle.Auto)
            return style;

        string n = name;
        if (n.Contains("Zone02")) return BossStyle.Dasher;
        if (n.Contains("Zone03")) return BossStyle.Summoner;
        if (n.Contains("Zone04")) return BossStyle.LaserSweep;
        if (n.Contains("Zone05")) return BossStyle.Warper;
        if (n.Contains("Final")) return BossStyle.Final;
        if (n.Contains("MiniBoss")) return BossStyle.None; // mini-boss (kể cả màn hướng dẫn) giữ kiểu bắn thường
        return BossStyle.Sweeper;
    }

    /// <summary>
    /// Vòng lặp Boss chia 2 pha:
    /// 1) ENTRY: trượt từ trên xuống độ cao chiến đấu (dùng easing smoothstep).
    /// 2) FIGHT: dao động ngang/dọc quanh vị trí gốc, càng mất máu càng nhanh/to hơn
    ///    (theo phase), đồng thời đổi màu sprite + tốc độ bắn qua ApplyPhase.
    /// </summary>
    private void Update()
    {
        if (enemy == null || enemy.IsDead || Time.timeScale <= 0f)
            return;

        // Giai đoạn 1: trượt xuống từ phía trên màn hình cho tới độ cao chiến đấu.
        if (!hasEntered)
        {
            entryTimer += Time.deltaTime;
            float progress = Mathf.Clamp01(entryTimer / Mathf.Max(0.01f, entryDuration));
            progress = progress * progress * (3f - 2f * progress);
            Vector3 pos = transform.position;
            pos.y = Mathf.Lerp(entryStartY, currentEntryTargetY, progress);
            transform.position = pos;

            if (progress >= 1f)
            {
                pos.y = currentEntryTargetY;
                transform.position = pos;
                hasEntered = true;
                movementInitialized = false;
            }

            return;
        }

        if (!movementInitialized)
        {
            baseLocalPosition = transform.localPosition;
            movementInitialized = true;
            swayTime = 0f;
            specialTimer = specialCooldown * 0.5f; // đòn đầu tiên đến sớm để người chơi thấy "chữ ký" của boss
            if (activeStyle == BossStyle.Auto)
                activeStyle = ResolveStyle();
        }

        int phase = GetPhase(enemy.HealthRatio);
        if (phase != currentPhase)
        {
            currentPhase = phase;
            ApplyPhase(phase);
        }

        float speedMultiplier = phase == 3
            ? phase3Multiplier
            : phase == 2 ? phase2Multiplier : 1f;

        if (specialRoutine == null && activeStyle != BossStyle.None)
        {
            specialTimer += Time.deltaTime * speedMultiplier;
            if (specialTimer >= specialCooldown)
            {
                specialTimer = 0f;
                specialRoutine = StartCoroutine(RunSpecial());
            }
        }

        if (specialMovement)
            return;

        // Tích luỹ thời gian theo tốc độ phase để đổi phase không làm Boss nhảy vị trí.
        swayTime += Time.deltaTime * speedMultiplier;
        transform.localPosition = baseLocalPosition + SwayOffset();
    }

    private Vector3 SwayOffset()
    {
        float t = swayTime * horizontalFrequency;
        return new Vector3(
            Mathf.Sin(t) * horizontalAmplitude * (currentPhase == 3 ? 1.15f : 1f),
            Mathf.Sin(t * 0.55f) * verticalAmplitude,
            0f);
    }

    // =====================================================================
    // ĐÒN ĐẶC TRƯNG
    // =====================================================================

    private IEnumerator RunSpecial()
    {
        BossStyle move = activeStyle;
        if (move == BossStyle.Final)
            move = currentPhase == 1 ? BossStyle.Dasher : currentPhase == 2 ? BossStyle.Summoner : BossStyle.Warper;

        switch (move)
        {
            case BossStyle.Dasher: yield return Dash(); break;
            case BossStyle.Summoner: yield return Summon(); break;
            case BossStyle.LaserSweep: yield return LaserSweep(); break;
            case BossStyle.Warper: yield return Warp(); break;
            default: yield return AimedFans(); break;
        }

        // Boss cuối ở phase 3 nối thêm một vệt quét sau khi dịch chuyển.
        if (activeStyle == BossStyle.Final && currentPhase >= 2 && Alive)
            yield return LaserSweep();

        specialRoutine = null;
    }

    private bool Alive => enemy != null && !enemy.IsDead && isActiveAndEnabled;

    /// <summary>Báo trước đòn: chớp trắng + rung nhẹ, đủ thời gian để người chơi kịp phản ứng.</summary>
    private IEnumerator Telegraph(float seconds)
    {
        enemy.SetTintColor(new Color(1f, 1f, 0.75f, 1f));
        CameraShake.Play(0.12f);
        yield return new WaitForSeconds(seconds);
        ApplyPhaseTint(currentPhase);
    }

    /// <summary>Sweeper: ba quạt 5 viên nhắm theo người chơi.</summary>
    private IEnumerator AimedFans()
    {
        yield return Telegraph(0.35f);
        for (int volley = 0; volley < 3 && Alive; volley++)
        {
            FireFan(enemy.DirectionToPlayer(), 5, 40f);
            yield return new WaitForSeconds(0.35f);
        }
    }

    /// <summary>Dasher: lao ngang tới chỗ người chơi, xả quạt đạn rồi quay về.</summary>
    private IEnumerator Dash()
    {
        specialMovement = true;
        enemy.SuppressVolleys = true;
        yield return Telegraph(0.45f);

        Vector3 start = transform.position;
        Vector3 target = start;
        target.x = ClampToScreenX(PlayerX(start.x));
        target.y = start.y - 1f;

        yield return MoveTo(start, target, 0.3f);
        if (Alive)
            FireFan(Vector3.down, currentPhase >= 3 ? 9 : 7, 80f);
        yield return new WaitForSeconds(0.5f);
        yield return MoveTo(transform.position, start, 0.6f);

        enemy.SuppressVolleys = false;
        specialMovement = false;
    }

    /// <summary>Summoner: gọi tàu con (Spawner theo dõi như Carrier), phase cao gọi hai đợt.</summary>
    private IEnumerator Summon()
    {
        GameObject minion = MinionPrefab();
        if (minion == null)
        {
            yield return AimedFans();
            yield break;
        }

        int waves = currentPhase >= 2 ? 2 : 1;
        for (int i = 0; i < waves && Alive; i++)
        {
            yield return Telegraph(0.3f);
            enemy.SummonMinions(minion);
            VfxSpawner.SpawnExplosion(transform.position, 0.8f, new Color(0.6f, 1f, 0.5f, 1f));
            yield return new WaitForSeconds(0.8f);
        }
    }

    /// <summary>LaserSweep: rèm đạn quét từ trái sang phải (phase 3 quét cả chiều về).</summary>
    private IEnumerator LaserSweep()
    {
        enemy.SuppressVolleys = true;
        yield return Telegraph(0.4f);

        int passes = currentPhase >= 3 ? 2 : 1;
        const int shotsPerPass = 24;
        for (int pass = 0; pass < passes && Alive; pass++)
        {
            for (int i = 0; i < shotsPerPass && Alive; i++)
            {
                float t = i / (float)(shotsPerPass - 1);
                if (pass % 2 == 1) t = 1f - t;
                float angle = (-90f + Mathf.Lerp(-65f, 65f, t)) * Mathf.Deg2Rad;
                enemy.FireBullet(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
                yield return new WaitForSeconds(0.06f);
            }
        }

        enemy.SuppressVolleys = false;
    }

    /// <summary>Warper: thu nhỏ biến mất, hiện ra chỗ khác rồi bung vòng đạn.</summary>
    private IEnumerator Warp()
    {
        specialMovement = true;
        enemy.SuppressVolleys = true;
        yield return Telegraph(0.3f);

        yield return ScaleTo(Vector3.zero, 0.25f);
        Vector3 pos = transform.position;
        float currentX = pos.x;
        for (int tries = 0; tries < 4 && Mathf.Abs(pos.x - currentX) < 1.5f; tries++)
            pos.x = ClampToScreenX(Random.Range(-10f, 10f));
        transform.position = pos;
        // Dao động tiếp tục quanh chỗ mới thay vì giật về tâm cũ.
        baseLocalPosition = transform.localPosition - SwayOffset();
        yield return ScaleTo(baseScale, 0.25f);

        if (Alive)
        {
            FireRing(12, 0f);
            if (currentPhase >= 3)
            {
                yield return new WaitForSeconds(0.3f);
                FireRing(12, 15f);
            }
        }

        enemy.SuppressVolleys = false;
        specialMovement = false;
    }

    private IEnumerator MoveTo(Vector3 from, Vector3 to, float seconds)
    {
        for (float t = 0f; t < seconds && Alive; t += Time.deltaTime)
        {
            float k = t / seconds;
            transform.position = Vector3.Lerp(from, to, k * k * (3f - 2f * k));
            yield return null;
        }
        if (Alive)
            transform.position = to;
    }

    private IEnumerator ScaleTo(Vector3 target, float seconds)
    {
        Vector3 from = transform.localScale;
        for (float t = 0f; t < seconds && Alive; t += Time.deltaTime)
        {
            transform.localScale = Vector3.Lerp(from, target, t / seconds);
            yield return null;
        }
        transform.localScale = target;
    }

    private void FireFan(Vector3 center, int count, float spreadDegrees)
    {
        float baseAngle = Mathf.Atan2(center.y, center.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? i / (float)(count - 1) - 0.5f : 0f;
            float rad = (baseAngle + t * spreadDegrees) * Mathf.Deg2Rad;
            enemy.FireBullet(new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f));
        }
    }

    private void FireRing(int count, float offsetDegrees)
    {
        for (int i = 0; i < count; i++)
        {
            float rad = (offsetDegrees + 360f / count * i) * Mathf.Deg2Rad;
            enemy.FireBullet(new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f));
        }
    }

    private static float PlayerX(float fallback)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        return player != null ? player.transform.position.x : fallback;
    }

    private static float ClampToScreenX(float x)
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic)
            return x;
        float half = cam.orthographicSize * cam.aspect - 0.9f;
        return Mathf.Clamp(x, cam.transform.position.x - half, cam.transform.position.x + half);
    }

    private static GameObject MinionPrefab()
    {
        if (minionPrefab == null)
            minionPrefab = Resources.Load<GameObject>(MinionResource);
        return minionPrefab;
    }

    /// <summary>
    /// Xác định phase (1..3) dựa trên tỉ lệ máu còn lại:
    /// càng ít máu thì phase càng cao (Boss càng hung hăng).
    /// </summary>
    private int GetPhase(float healthRatio)
    {
        if (healthRatio <= phase3Threshold)
            return 3;
        if (healthRatio <= phase2Threshold)
            return 2;
        return 1;
    }

    /// <summary>
    /// Tính độ cao đích khi vào màn, đảm bảo Boss không trôi quá thấp:
    /// nếu là camera orthographic thì lấy cao hơn mức y của "làn trên" màn hình.
    /// </summary>
    private float GetSafeEntryTargetY()
    {
        float targetY = entryTargetY;
        Camera cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            float upperLaneY = cam.ViewportToWorldPoint(
                new Vector3(0.5f, 0.62f, Mathf.Abs(cam.transform.position.z))).y;
            targetY = Mathf.Max(targetY, upperLaneY);
        }
        return targetY;
    }

    /// <summary>
    /// Áp hiệu ứng khi đổi phase: tăng tốc độ bắn (SetFireRateMultiplier),
    /// báo Enemy dùng combo đạn của phase đó (SetBossPhase) và đổi màu sprite
    /// (tím hồng ở phase 2, đỏ ở phase 3) để người chơi dễ nhận biết.
    /// </summary>
    private void ApplyPhase(int phase)
    {
        if (enemy != null)
        {
            enemy.SetFireRateMultiplier(phase == 3 ? phase3Multiplier : phase == 2 ? phase2Multiplier : 1f);
            enemy.SetBossPhase(phase);

            ApplyPhaseTint(phase);
        }

        // Đổi phase (trừ lúc vào màn) = khoảnh khắc lớn: rung + nổ nhẹ để người chơi nhận ra.
        if (phase > 1)
        {
            CameraShake.Play(0.35f);
            HitStop.Play(0.06f);
            VfxSpawner.SpawnExplosion(transform.position, 1.4f, phase == 3 ? new Color(1f, 0.3f, 0.3f, 1f) : new Color(1f, 0.6f, 0.9f, 1f));
        }
    }

    // Màu phase đi qua Enemy để hiệu ứng chớp trúng đạn không xoá mất màu.
    private void ApplyPhaseTint(int phase)
    {
        if (enemy == null)
            return;
        switch (phase)
        {
            case 2: enemy.SetTintColor(new Color(1f, 0.72f, 0.9f, 1f)); break;
            case 3: enemy.SetTintColor(new Color(1f, 0.4f, 0.45f, 1f)); break;
            default: enemy.SetTintColor(null); break;
        }
    }
}
