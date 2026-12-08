using System.Collections.Generic;
using GalaxyStrike.Data;
using UnityEngine;
using SkillId = GalaxyStrike.Data.RunSkillCatalog.Id;

/// <summary>
/// Roguelike trong trận: hạ quái nhận EXP, đầy thanh thì lên cấp và chọn 1 trong 3 thẻ
/// (<see cref="RunSkillCatalog"/>). Giữ cấp từng kỹ năng và chạy các vũ khí phụ.
/// PlayerController tự gắn component này; mỗi lần nạp GameScene là một trận mới.
/// </summary>
[DisallowMultipleComponent]
public sealed class RunSkills : MonoBehaviour
{
    public static RunSkills Instance { get; private set; }
    /// <summary>EXP, cấp hoặc kỹ năng thay đổi (UI vẽ lại).</summary>
    public static event System.Action Changed;

    public int RunLevel { get; private set; } = 1;
    public int Exp { get; private set; }
    /// <summary>Số lần chọn thẻ còn nợ; bắt đầu bằng 1 = thẻ khởi đầu trận.</summary>
    public int PendingPicks { get; private set; } = 1;
    public IReadOnlyDictionary<SkillId, int> Owned => owned;
    public int ExpToNext => RunSkillCatalog.ExpToNext(RunLevel,
        GameManager.Instance != null ? GameManager.Instance.TotalEnemiesInLevel : 120);

    private static readonly Color BoltColor = new Color(0.55f, 0.85f, 1f, 1f);
    private static readonly Color LevelUpColor = new Color(0.45f, 1f, 0.55f, 1f);

    private readonly Dictionary<SkillId, int> owned = new Dictionary<SkillId, int>();
    private readonly System.Random rng = new System.Random();
    private readonly List<Transform> drones = new List<Transform>();
    private readonly List<Enemy> zapTargets = new List<Enemy>();
    private PlayerController player;
    private PlayerEquipment equipment;
    private float missileTimer, droneTimer, sideTimer, shockTimer, zapTimer, barrierTimer;
    private LineRenderer bolt;
    private float expBonusPercent, expRemainder;
    private float boltAlpha;

    private void Awake()
    {
        Instance = this;
        player = GetComponent<PlayerController>();
        equipment = GetComponent<PlayerEquipment>();
        if (GalaxyStrike.Save.SaveManager.Instance != null)
            expBonusPercent = GalaxyStrike.Save.SaveManager.Instance.GetLoadoutBonus().ExpPercent;
        RunSkillUI.Create(this);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public int Level(SkillId id) => owned.TryGetValue(id, out int level) ? level : 0;

    public void AddExp(int amount, Vector3 worldPosition)
    {
        if (amount <= 0 || (GameManager.Instance != null && GameManager.Instance.IsRoundOver))
            return;

        // Chip trang bị: +% EXP, phần lẻ dồn sang lần sau.
        expRemainder += amount * expBonusPercent / 100f;
        int bonus = (int)expRemainder;
        expRemainder -= bonus;
        Exp += amount + bonus;
        int before = RunLevel;
        for (int need = ExpToNext; Exp >= need; need = ExpToNext)
        {
            Exp -= need;
            RunLevel++;
            PendingPicks++;
        }
        if (RunLevel > before)
            DamageNumbers.ShowText("LEVEL UP!", transform.position + Vector3.up * 0.6f, LevelUpColor);
        Changed?.Invoke();
    }

    /// <summary>3 thẻ cho lần chọn kế tiếp (rỗng = không còn gì để nâng).</summary>
    public List<SkillId> RollChoices() => RunSkillCatalog.Roll(owned, rng, IsBlocked, RunCap);

    /// <summary>Cấp tối đa trong trận do Skill Lab quyết định (0 = chưa mở khoá).</summary>
    public static int RunCap(SkillId id)
    {
        var save = GalaxyStrike.Save.SaveManager.Instance;
        int lab = save != null ? save.GetSkillLabLevel(id) : RunSkillCatalog.DefaultLabLevel(id);
        return RunSkillCatalog.RunCap(id, lab);
    }

    private bool IsBlocked(SkillId id) =>
        (id == SkillId.Missile && (equipment == null || equipment.RocketPrefab == null)) ||
        (id == SkillId.Firepower && player != null && player.CurrentBulletLevel >= player.MaxBulletLevel);

    /// <summary>Bỏ qua lần chọn hiện tại (không còn thẻ hợp lệ).</summary>
    public void SkipPick()
    {
        PendingPicks = Mathf.Max(0, PendingPicks - 1);
        Changed?.Invoke();
    }

    public void Choose(SkillId id)
    {
        PendingPicks = Mathf.Max(0, PendingPicks - 1);
        int level = Level(id) + 1;
        owned[id] = level;

        switch (id)
        {
            case SkillId.Firepower: player.UpgradeBulletCount(1); break;
            case SkillId.Attack: player.RunBonusDamage++; break;
            case SkillId.RapidFire: player.RunFireRateScale /= 1.12f; break;
            case SkillId.Hull: player.AddMaxHealth(1, 1); break;
            case SkillId.Drone: EnsureDrones(level >= 2 ? 2 : 1); break;
        }

        AudioManager.Play(SfxCue.PowerUp);
        VfxSpawner.SpawnPickup(transform.position, true);
        Changed?.Invoke();
    }

    private void Update()
    {
        UpdateBolt();
        if (Time.timeScale <= 0f || player == null || player.IsDowned ||
            (GameManager.Instance != null && GameManager.Instance.IsRoundOver))
            return;

        float dt = Time.deltaTime;
        TickMissiles(dt);
        TickDrones(dt);
        TickSideCannons(dt);
        TickShockwave(dt);
        TickLightning(dt);
        TickBarrier(dt);
    }

    private bool Due(ref float timer, float interval, float dt)
    {
        timer += dt;
        if (timer < interval) return false;
        timer = 0f;
        return true;
    }

    private void TickMissiles(float dt)
    {
        int level = Level(SkillId.Missile);
        if (level == 0 || !Due(ref missileTimer, level >= 5 ? 1.2f : level >= 3 ? 1.6f : 2f, dt))
            return;

        int count = 1 + (level >= 2 ? 1 : 0) + (level >= 4 ? 1 : 0);
        for (int i = 0; i < count; i++)
        {
            float x = (i - (count - 1) * 0.5f) * 0.45f;
            GameObject rocket = BulletPool.Instance.Spawn(equipment.RocketPrefab,
                transform.position + new Vector3(x, 0.3f, 0f), Quaternion.Euler(0f, 0f, -x * 40f));
            if (rocket != null && rocket.TryGetComponent(out HomingProjectile homing))
                homing.Initialize(player.PlayerDamage + 1);
        }
    }

    private void TickDrones(float dt)
    {
        int level = Level(SkillId.Drone);
        float interval = 0.55f * (level >= 3 ? 0.75f : 1f) * (level >= 5 ? 0.75f : 1f);
        if (level == 0 || !Due(ref droneTimer, interval, dt))
            return;

        foreach (Transform drone in drones)
        {
            Vector3 muzzle = drone.position + Vector3.up * 0.2f;
            if (level >= 4)
            {
                player.FireExtraBullet(muzzle + Vector3.left * 0.07f, Quaternion.identity);
                player.FireExtraBullet(muzzle + Vector3.right * 0.07f, Quaternion.identity);
            }
            else
            {
                player.FireExtraBullet(muzzle, Quaternion.identity);
            }
        }
    }

    private void TickSideCannons(float dt)
    {
        int level = Level(SkillId.SideCannon);
        float interval = 0.9f / (1f + (level >= 2 ? 0.2f : 0f) + (level >= 4 ? 0.2f : 0f));
        if (level == 0 || !Due(ref sideTimer, interval, dt))
            return;

        int perSide = 1 + (level >= 3 ? 1 : 0) + (level >= 5 ? 1 : 0);
        for (int i = 0; i < perSide; i++)
        {
            float angle = 22f + i * 14f;
            player.FireExtraBullet(transform.position + Vector3.left * 0.25f, Quaternion.Euler(0f, 0f, angle));
            player.FireExtraBullet(transform.position + Vector3.right * 0.25f, Quaternion.Euler(0f, 0f, -angle));
        }
    }

    private void TickShockwave(float dt)
    {
        int level = Level(SkillId.Shockwave);
        if (level == 0 || !Due(ref shockTimer, level >= 4 ? 3f : 4f, dt))
            return;

        float radius = 2.2f * (level >= 2 ? 1.2f : 1f);
        int damage = 3 + (level >= 3 ? 2 : 0) + player.RunBonusDamage;
        Vector2 center = transform.position;
        float radiusSq = radius * radius;
        PlayerSkillVfx.PlayPulse(player, radius);
        CameraShake.Play(0.15f);

        if (level >= 5)
        {
            foreach (EnemyBullet bullet in FindObjectsByType<EnemyBullet>(FindObjectsSortMode.None))
                if (((Vector2)bullet.transform.position - center).sqrMagnitude <= radiusSq)
                    BulletPool.Release(bullet.gameObject);
        }

        // Duyệt ngược: quái chết tự gỡ khỏi ActiveEnemies trong lúc lặp.
        var enemies = Enemy.ActiveEnemies;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            if (i >= enemies.Count) continue;
            Enemy enemy = enemies[i];
            if (enemy != null && ((Vector2)enemy.transform.position - center).sqrMagnitude <= radiusSq)
                enemy.TakeDamage(damage);
        }
    }

    private void TickLightning(float dt)
    {
        int level = Level(SkillId.Lightning);
        if (level == 0 || !Due(ref zapTimer, level >= 5 ? 1.6f : 2.5f, dt))
            return;

        int targets = 2 + (level >= 2 ? 1 : 0) + (level >= 4 ? 2 : 0);
        int damage = 2 + (level >= 3 ? 2 : 0) + player.RunBonusDamage;
        Camera cam = Camera.main;

        // Xích sét: từ tàu nhảy tới quái gần nhất chưa trúng, lặp lại.
        zapTargets.Clear();
        Vector3 from = transform.position;
        for (int t = 0; t < targets; t++)
        {
            Enemy best = null;
            float bestSq = float.MaxValue;
            foreach (Enemy enemy in Enemy.ActiveEnemies)
            {
                if (enemy == null || enemy.IsDead || zapTargets.Contains(enemy)) continue;
                if (cam != null && cam.WorldToViewportPoint(enemy.transform.position).y > 1f) continue;
                float sq = (enemy.transform.position - from).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = enemy; }
            }
            if (best == null) break;
            zapTargets.Add(best);
            from = best.transform.position;
        }
        if (zapTargets.Count == 0) return;

        DrawBolt();
        AudioManager.Play(SfxCue.Skill);
        foreach (Enemy enemy in zapTargets)
        {
            VfxSpawner.SpawnHitSpark(enemy.transform.position, BoltColor);
            enemy.TakeDamage(damage);
        }
    }

    private void TickBarrier(float dt)
    {
        int level = Level(SkillId.Barrier);
        if (level == 0 || !Due(ref barrierTimer, level >= 3 ? 8f : level == 2 ? 11f : 14f, dt))
            return;

        const float Duration = 1.5f;
        if (equipment != null) equipment.ActivateShield(Duration);
        else player.GrantInvulnerability(Duration);
        PlayerSkillVfx.PlayAegis(player, Duration);
    }

    private void EnsureDrones(int count)
    {
        SpriteRenderer hull = GetComponent<SpriteRenderer>();
        RunSkillArtSO art = RunSkillArtSO.Load();
        Sprite sprite = art != null && art.drone != null ? art.drone : hull != null ? hull.sprite : null;

        while (drones.Count < count)
        {
            var go = new GameObject("RunDrone_" + drones.Count);
            go.transform.SetParent(transform, false);
            float side = drones.Count == 0 ? -1f : 1f;
            go.transform.localPosition = new Vector3(side * 0.75f, -0.25f, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (hull != null)
            {
                sr.sortingLayerID = hull.sortingLayerID;
                sr.sortingOrder = hull.sortingOrder;
            }
            // Drone cao ~45% thân tàu, bất kể ảnh drone dùng PPU nào.
            if (sprite != null && hull != null && hull.sprite != null)
            {
                float target = hull.bounds.size.y * 0.45f;
                float scale = target / Mathf.Max(0.01f, sprite.bounds.size.y) / Mathf.Max(0.01f, transform.lossyScale.y);
                go.transform.localScale = Vector3.one * scale;
            }
            drones.Add(go.transform);
        }
    }

    private void DrawBolt()
    {
        if (bolt == null)
        {
            var go = new GameObject("RunLightning");
            bolt = go.AddComponent<LineRenderer>();
            bolt.material = new Material(VfxShaders.Additive);
            bolt.widthMultiplier = 0.08f;
            bolt.useWorldSpace = true;
            bolt.sortingOrder = 50;
        }

        // Mỗi đoạn chia 4 khúc gấp ngẫu nhiên cho ra dáng tia sét.
        const int Segments = 4;
        bolt.positionCount = zapTargets.Count * Segments + 1;
        Vector3 from = transform.position;
        int index = 0;
        bolt.SetPosition(index++, from);
        foreach (Enemy enemy in zapTargets)
        {
            Vector3 to = enemy.transform.position;
            Vector3 normal = Vector3.Cross(to - from, Vector3.forward).normalized;
            for (int s = 1; s <= Segments; s++)
            {
                Vector3 p = Vector3.Lerp(from, to, s / (float)Segments);
                if (s < Segments) p += normal * Random.Range(-0.2f, 0.2f);
                bolt.SetPosition(index++, p);
            }
            from = to;
        }
        boltAlpha = 1f;
        bolt.enabled = true;
    }

    private void UpdateBolt()
    {
        if (bolt == null || !bolt.enabled) return;
        boltAlpha -= Time.deltaTime * 6f;
        if (boltAlpha <= 0f) { bolt.enabled = false; return; }
        Color c = BoltColor;
        c.a = boltAlpha;
        bolt.startColor = bolt.endColor = c;
    }
}
