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
    private float beamTimer, beamLeft, beamTick, slashTimer, seekerTimer, sawAngle;
    private LineRenderer bolt, slash;
    private readonly LineRenderer[] beams = new LineRenderer[2];
    private const float TwinLanceOffset = 0.45f;
    private float echoDelay = -1f;
    private readonly Collider2D[] bulletBuffer = new Collider2D[16];
    private static readonly ContactFilter2D BulletFilter = new ContactFilter2D { useTriggers = true };
    private float expBonusPercent, expRemainder;
    private float boltAlpha, slashAlpha;
    private readonly List<Transform> saws = new List<Transform>();
    private readonly Dictionary<Enemy, float> sawNextHit = new Dictionary<Enemy, float>();
    private static Sprite sawSprite, shardSprite;

    private static readonly Color BeamCore = new Color(1f, 1f, 0.85f, 1f);
    private static readonly Color BeamColor = new Color(1f, 0.55f, 0.15f, 0.7f);
    private static readonly Color SlashColor = new Color(0.75f, 0.55f, 1f, 1f);
    private static readonly Color SawColor = new Color(0.7f, 0.95f, 1f, 1f);
    private static readonly Color ShardColor = new Color(0.55f, 1f, 0.8f, 1f);

    private void Awake()
    {
        Instance = this;
        player = GetComponent<PlayerController>();
        equipment = GetComponent<PlayerEquipment>();
        if (GalaxyStrike.Save.SaveManager.Instance != null)
            expBonusPercent = GalaxyStrike.Save.SaveManager.Instance.GetLoadoutBonus().ExpPercent;
        RunSkillUI.Create(this);
        BattleSuppliesUI.Create(this);
        Enemy.OnEnemyDied += OnEnemyDied;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Enemy.OnEnemyDied -= OnEnemyDied;
        // Cưa/tia không phải con của tàu: tàu bị huỷ (Game Over) thì dọn theo.
        foreach (Transform saw in saws)
            if (saw != null) Destroy(saw.gameObject);
        foreach (LineRenderer line in beams)
            if (line != null) Destroy(line.gameObject);
        if (slash != null) Destroy(slash.gameObject);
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

    /// <summary>Vũ khí vừa đạt cấp tối đa và đang chờ chọn nhánh tiến hoá (thẻ thưởng, không tốn lượt).</summary>
    public SkillId? PendingEvolution { get; private set; }

    public List<SkillId> EvolutionChoices() =>
        PendingEvolution != null ? RunSkillCatalog.Evolutions(PendingEvolution.Value, owned) : new List<SkillId>();

    /// <summary>Số lần "Battle Supplies" (3 nâng cấp miễn phí) đang chờ mở, nhận khi hạ mini-boss.</summary>
    public int PendingSupplies { get; private set; }
    private int lastSupplyWave = -1;
    private EnemySpawner spawner;

    private void OnEnemyDied(Enemy enemy)
    {
        if (enemy == null || !enemy.IsBoss) return;
        if (spawner == null) spawner = FindFirstObjectByType<EnemySpawner>();
        int wave = spawner != null ? spawner.CurrentWaveNumber : 0;
        // Boss cuối kết thúc màn; boss nhiều thân chỉ thưởng một lần mỗi wave.
        if (spawner != null && wave >= spawner.WaveCount) return;
        if (wave == lastSupplyWave) return;
        lastSupplyWave = wave;
        PendingSupplies++;
        Changed?.Invoke();
    }

    /// <summary>Rút <paramref name="count"/> nâng cấp nối tiếp (lần sau tính cả lần trước); có thể ít hơn khi gần max hết.</summary>
    public List<SkillId> RollSupplies(int count) => RunSkillCatalog.RollSequence(owned, count, rng, IsBlocked, RunCap);

    public void ConsumeSupply()
    {
        PendingSupplies = Mathf.Max(0, PendingSupplies - 1);
        Changed?.Invoke();
    }

    /// <param name="free">Thẻ thưởng (Battle Supplies): không trừ lượt chọn khi lên cấp.</param>
    public void Choose(SkillId id, bool free = false)
    {
        RunSkillCatalog.Skill skill = RunSkillCatalog.Get(id);
        if (skill.IsEvolution) PendingEvolution = null;
        else if (!free) PendingPicks = Mathf.Max(0, PendingPicks - 1);
        int level = Level(id) + 1;
        owned[id] = level;

        if (skill.IsWeapon && level >= skill.MaxLevel && RunSkillCatalog.Evolutions(id, owned).Count > 0)
            PendingEvolution = id;

        switch (id)
        {
            case SkillId.Firepower: player.UpgradeBulletCount(1); break;
            case SkillId.Attack: player.RunBonusDamage++; break;
            case SkillId.RapidFire: player.RunFireRateScale /= 1.12f; break;
            case SkillId.Hull: player.AddMaxHealth(1, 1); break;
            case SkillId.Drone: EnsureDrones(level >= 2 ? 2 : 1); break;
            case SkillId.LuckyStar:
                player.RunCritChance += 0.1f;
                if (level >= 2) player.RunCritMultiplier += 0.5f;
                break;
            case SkillId.VitalCore:
                int extra = Mathf.Max(1, Mathf.RoundToInt(player.MaxHealth * 0.2f));
                player.AddMaxHealth(extra, extra);
                break;
            case SkillId.PhaseShrink: transform.localScale *= 0.88f; break;
        }

        AudioManager.Play(SfxCue.PowerUp);
        VfxSpawner.SpawnPickup(transform.position, true);
        Changed?.Invoke();
    }

    private void Update()
    {
        FadeLine(bolt, ref boltAlpha, BoltColor, 6f);
        FadeLine(slash, ref slashAlpha, SlashColor, 5f);
        if (Time.timeScale <= 0f || player == null || player.IsDowned ||
            (GameManager.Instance != null && GameManager.Instance.IsRoundOver))
        {
            if (Time.timeScale > 0f)
                foreach (LineRenderer line in beams)
                    if (line != null) line.enabled = false;
            return;
        }

        float dt = Time.deltaTime;
        TickMissiles(dt);
        TickDrones(dt);
        TickSideCannons(dt);
        TickShockwave(dt);
        TickLightning(dt);
        TickBarrier(dt);
        TickSolarLance(dt);
        TickStarSaws(dt);
        TickNovaSlash(dt);
        TickSeekerShards(dt);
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
                homing.Initialize(player.RollCrit(player.PlayerDamage + 1));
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
                enemy.TakeDamage(player.RollCrit(damage));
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
            enemy.TakeDamage(player.RollCrit(damage));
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

    private static void FadeLine(LineRenderer line, ref float alpha, Color color, float speed)
    {
        if (line == null || !line.enabled) return;
        alpha -= Time.deltaTime * speed;
        if (alpha <= 0f) { line.enabled = false; return; }
        color.a = alpha;
        line.startColor = line.endColor = color;
    }

    private static LineRenderer NewLine(string name, float width, int sortingOrder)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.material = new Material(VfxShaders.Additive);
        line.widthMultiplier = width;
        line.useWorldSpace = true;
        line.sortingOrder = sortingOrder;
        line.enabled = false;
        return line;
    }

    // ---------------------------------------------------------------------
    // SOLAR LANCE: tia nóng bắn thẳng lên, đốt mọi quái trong cột.
    // ---------------------------------------------------------------------

    private void TickSolarLance(float dt)
    {
        int level = Level(SkillId.SolarLance);
        if (level == 0) return;

        int over = Level(SkillId.LanceOvercharge);
        if (beamLeft <= 0f)
        {
            if (!Due(ref beamTimer, level >= 5 ? 3.5f : 5f, dt)) return;
            beamLeft = (2f + (level >= 3 ? 1f : 0f) + over * 0.5f) * (Level(SkillId.EternalLance) > 0 ? 2f : 1f);
            beamTick = 0f;
            AudioManager.Play(SfxCue.Skill);
        }

        bool twin = Level(SkillId.TwinLance) > 0;
        for (int b = 0; b < beams.Length; b++)
            if (beams[b] == null) beams[b] = NewLine("RunSolarLance_" + b, 0.35f, 45);

        beamLeft -= dt;
        if (beamLeft <= 0f) { foreach (LineRenderer line in beams) line.enabled = false; return; }

        float width = 0.35f * (level >= 2 ? 1.4f : 1f) * (1f + 0.2f * over);
        Vector3 from = transform.position + Vector3.up * 0.3f;
        Camera cam = Camera.main;
        float top = cam != null ? cam.ViewportToWorldPoint(new Vector3(0.5f, 1.05f, 0f)).y : from.y + 12f;
        for (int b = 0; b < beams.Length; b++)
        {
            LineRenderer line = beams[b];
            line.enabled = twin || b == 0;
            if (!line.enabled) continue;
            float x = from.x + (twin ? (b == 0 ? -TwinLanceOffset : TwinLanceOffset) : 0f);
            line.positionCount = 2;
            line.SetPosition(0, new Vector3(x, from.y, from.z));
            line.SetPosition(1, new Vector3(x, top, from.z));
            line.widthMultiplier = width * Random.Range(0.85f, 1.1f);
            line.startColor = BeamCore;
            line.endColor = BeamColor;
        }

        beamTick -= dt;
        if (beamTick > 0f) return;
        beamTick = 0.25f;

        int damage = 1 + (level >= 4 ? 1 : 0) + player.RunBonusDamage;
        float reach = width * 0.5f + 0.35f; // + nửa thân quái
        var enemies = Enemy.ActiveEnemies;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            if (i >= enemies.Count) continue;
            Enemy enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;
            Vector3 p = enemy.transform.position;
            if (p.y < from.y - 0.2f || p.y > top) continue;
            // Quái nằm giữa hai tia đôi chỉ bị tính một lần.
            float dx = Mathf.Abs(p.x - from.x);
            bool inside = twin ? Mathf.Abs(dx - TwinLanceOffset) <= reach : dx <= reach;
            if (inside)
                enemy.TakeDamage(player.RollCrit(damage), new Vector3(p.x, p.y, p.z));
        }
    }

    // ---------------------------------------------------------------------
    // STAR SAWS: lưỡi cưa xoay quanh tàu, mỗi quái bị cắt tối đa 2 lần/giây.
    // ---------------------------------------------------------------------

    private void TickStarSaws(float dt)
    {
        int level = Level(SkillId.StarSaws);
        if (level == 0) return;

        int count = 1 + (level >= 2 ? 1 : 0) + (level >= 4 ? 1 : 0) + Level(SkillId.TwinOrbit)
                    + (Level(SkillId.SawTempest) > 0 ? 2 : 0);
        EnsureSaws(count);
        bool barrier = Level(SkillId.BladeBarrier) > 0;
        float radius = 1.1f * (level >= 5 ? 1.25f : 1f);
        sawAngle += 200f * (level >= 5 ? 1.5f : 1f) * dt;
        int damage = 2 + (level >= 3 ? 2 : 0) + player.RunBonusDamage;
        const float HitRadius = 0.45f;

        if (sawNextHit.Count > 64) sawNextHit.Clear();
        float now = Time.time;
        for (int s = 0; s < saws.Count; s++)
        {
            float a = (sawAngle + s * 360f / saws.Count) * Mathf.Deg2Rad;
            Vector3 pos = transform.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
            saws[s].position = pos;
            saws[s].Rotate(0f, 0f, -720f * dt);

            if (barrier)
            {
                int n = Physics2D.OverlapCircle(pos, HitRadius, BulletFilter, bulletBuffer);
                for (int b = 0; b < n; b++)
                    if (bulletBuffer[b] != null && bulletBuffer[b].TryGetComponent(out EnemyBullet bullet))
                        BulletPool.Release(bullet.gameObject);
            }

            var enemies = Enemy.ActiveEnemies;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                if (i >= enemies.Count) continue;
                Enemy enemy = enemies[i];
                if (enemy == null || enemy.IsDead) continue;
                if (((Vector2)(enemy.transform.position - pos)).sqrMagnitude > HitRadius * HitRadius) continue;
                if (sawNextHit.TryGetValue(enemy, out float next) && now < next) continue;
                sawNextHit[enemy] = now + 0.5f;
                enemy.TakeDamage(player.RollCrit(damage), pos);
            }
        }
    }

    private void EnsureSaws(int count)
    {
        if (saws.Count >= count) return;
        if (sawSprite == null) sawSprite = MakeSawSprite();
        SpriteRenderer hull = GetComponent<SpriteRenderer>();
        while (saws.Count < count)
        {
            // Không làm con của tàu: PHASE SHRINK thu nhỏ tàu nhưng không thu bán kính cưa.
            var sr = new GameObject("RunStarSaw").AddComponent<SpriteRenderer>();
            sr.sprite = sawSprite;
            sr.color = SawColor;
            if (hull != null) { sr.sortingLayerID = hull.sortingLayerID; sr.sortingOrder = hull.sortingOrder + 2; }
            saws.Add(sr.transform);
        }
    }

    // ---------------------------------------------------------------------
    // NOVA SLASH: chém nửa vòng phía trước (cấp 5: cả vòng).
    // ---------------------------------------------------------------------

    private void TickNovaSlash(float dt)
    {
        int level = Level(SkillId.NovaSlash);
        if (level == 0) return;

        // ECHO SLASH: nhát thứ hai 0.3s sau nhát chính.
        if (echoDelay > 0f)
        {
            echoDelay -= dt;
            if (echoDelay <= 0f) Slash(level);
        }

        if (!Due(ref slashTimer, level >= 4 ? 1.4f : 2f, dt))
            return;
        Slash(level);
        if (Level(SkillId.EchoSlash) > 0) echoDelay = 0.3f;
    }

    private void Slash(int level)
    {
        int edge = Level(SkillId.RazorEdge);
        float radius = 1.8f * (level >= 2 ? 1.25f : 1f) * (1f + 0.15f * edge)
                       * (Level(SkillId.CrescentNova) > 0 ? 1.5f : 1f);
        bool full = level >= 5;
        int damage = 3 + (level >= 3 ? 2 : 0) + edge + player.RunBonusDamage;
        Vector3 center = transform.position;

        bool hit = false;
        var enemies = Enemy.ActiveEnemies;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            if (i >= enemies.Count) continue;
            Enemy enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;
            Vector2 to = enemy.transform.position - center;
            if (to.sqrMagnitude > radius * radius || (!full && to.y < -0.1f)) continue;
            enemy.TakeDamage(player.RollCrit(damage));
            hit = true;
        }

        if (slash == null) slash = NewLine("RunNovaSlash", 0.16f, 46);
        const int Points = 24;
        float span = full ? 360f : 180f;
        slash.positionCount = Points + 1;
        for (int p = 0; p <= Points; p++)
        {
            float r = span * p / Points * Mathf.Deg2Rad;
            slash.SetPosition(p, center + new Vector3(Mathf.Cos(r), Mathf.Sin(r), 0f) * radius);
        }
        slash.enabled = true;
        slashAlpha = 1f;
        if (hit) AudioManager.Play(SfxCue.Skill);
    }

    // ---------------------------------------------------------------------
    // SEEKER SHARDS: phóng mảnh tự tìm quái (xem SeekerShard).
    // ---------------------------------------------------------------------

    private void TickSeekerShards(float dt)
    {
        int level = Level(SkillId.SeekerShards);
        if (level == 0 || !Due(ref seekerTimer, level >= 4 ? 1.8f : 2.5f, dt))
            return;

        if (shardSprite == null) shardSprite = MakeShardSprite();
        SpriteRenderer hull = GetComponent<SpriteRenderer>();
        int layer = hull != null ? hull.sortingLayerID : 0, order = hull != null ? hull.sortingOrder + 2 : 10;
        int count = 2 + (level >= 2 ? 1 : 0) + (level >= 5 ? 2 : 0) + Level(SkillId.ShardStorm)
                    + (Level(SkillId.ShardSwarm) > 0 ? 3 : 0);
        int damage = 2 + (level >= 3 ? 2 : 0) + player.RunBonusDamage;
        int pierce = Level(SkillId.SplinterShards) > 0 ? 3 : 1;
        for (int i = 0; i < count; i++)
        {
            float angle = count == 1 ? 0f : Mathf.Lerp(-60f, 60f, i / (float)(count - 1));
            SeekerShard.Launch(transform.position, angle, damage, pierce, shardSprite, layer, order, ShardColor);
        }
    }

    // ---------------------------------------------------------------------
    // Sprite vẽ bằng code (chưa có art riêng cho cưa/mảnh).
    // ---------------------------------------------------------------------

    private static Sprite MakeSawSprite()
    {
        const int Size = 64;
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float c = (Size - 1) * 0.5f;
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float dx = x - c, dy = y - c;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / c;
            float a = Mathf.Atan2(dy, dx);
            float edge = 0.78f + 0.2f * Mathf.Repeat(a / (Mathf.PI * 2f) * 8f, 1f); // 8 răng cưa
            bool solid = d <= edge && d >= 0.22f;
            float shade = d > edge - 0.12f ? 1f : 0.75f;
            tex.SetPixel(x, y, solid ? new Color(shade, shade, shade, 1f) : Color.clear);
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size / 0.6f);
    }

    private static Sprite MakeShardSprite()
    {
        const int W = 16, H = 40;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            // Hình thoi dài, mũi nhọn hướng lên.
            float half = (y < H * 0.3f ? y / (H * 0.3f) : (H - 1 - y) / (H * 0.7f)) * W * 0.5f;
            float dx = Mathf.Abs(x - (W - 1) * 0.5f);
            tex.SetPixel(x, y, dx <= half ? new Color(1f, 1f, 1f, dx <= half * 0.5f ? 1f : 0.7f) : Color.clear);
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), H / 0.42f);
    }
}
