using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Nhận sát thương, chết, rơi coin và power-up. (phần của <see cref="Enemy"/>)</summary>
public partial class Enemy
{
    // =====================================================================
    // SÁT THƯƠNG / CHẾT
    // =====================================================================

    /// <summary>
    /// Bị đạn của player bắn trúng: trừ HP, trừ HP tổng của màn (GameManager),
    /// rồi chết nếu HP ≤ 0, ngược lại chớp màu theo hiệu ứng riêng để báo trúng đạn.
    /// Bỏ qua khi đã chết, damage ≤ 0 hoặc đang phasing (warp-in chưa có hitbox).
    /// </summary>
    public void TakeDamage(int damage)
    {
        TakeDamage(damage, transform.position);
    }

    public void TakeDamage(int damage, Vector3 impactPosition)
    {
        if (isDead || damage <= 0 || isPhasing)
            return;

        // Chỉ phần máu thật sự mất mới trừ vào thanh HP màn (bắn dư không tính).
        int stageDamage = Mathf.Min(damage, Mathf.Max(0, health));
        health -= damage;
        DamageNumbers.Show(this, damage, impactPosition, health <= 0);

        if (Time.time >= nextHitEffectTime)
        {
            nextHitEffectTime = Time.time + 0.045f;
            Vector2 outward = impactPosition - transform.position;
            EnemyHitVfx.Emit(impactPosition, outward, hitColor, hitSparkCount, hitScale, hitSpread, hitPulse);
            if (health > 0)
                AudioManager.PlayAt(SfxCue.Hit, impactPosition);
        }

        if (countsTowardStageHp && GameManager.Instance != null)
            GameManager.Instance.OnEnemyDamaged(stageDamage);

        if (health <= 0)
        {
            Die();
        }
        else
        {
            if (flashRoutine != null)
                StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(DamageFlashRoutine());
        }
    }

    /// <summary>
    /// Hiệu ứng trúng đạn: chớp màu riêng của Enemy trong 0.08 giây rồi trả lại
    /// màu gốc (nếu quái chưa chết).
    /// </summary>
    private static GameObject fallbackPowerUpPrefab;
    private static readonly WaitForSeconds FlashWait = new WaitForSeconds(0.08f);

    private IEnumerator DamageFlashRoutine()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.Lerp(originalColor, hitColor, 0.65f);
            yield return FlashWait;
            if (!isDead && spriteRenderer != null)
                spriteRenderer.color = originalColor;
        }
        flashRoutine = null;
    }

    /// <summary>
    /// Quái chết vì bị hạ: tắt collider, nếu là loại Splitting thì tách thành nhiều
    /// quái con, rơi power-up/đồng xu, phát âm nổ, cộng điểm/coin/tiến độ qua GameManager,
    /// rồi tự huỷ object.
    /// </summary>
    private void Die()
    {
        if (isDead)
            return;

        isDead = true;
        if (cachedCollider != null)
            cachedCollider.enabled = false;

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        // Splitting: vỡ thành nhiều quái nhỏ trước khi biến mất.
        if (specialSpawn == SpecialSpawnType.Splitting && minionPrefab != null)
        {
            for (int i = 0; i < minionCount; i++)
            {
                float angle = (360f / minionCount) * i;
                Vector3 offset = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad), 0f) * 0.4f;

                // PATTERN: Factory — quái con tách ra cũng tạo qua EnemyFactory.
                Enemy child = EnemyFactory.Create(minionPrefab, transform.position + offset);
                if (child != null) SplitChildSpawned?.Invoke(this, child);
            }
        }

        TryDropPowerUp();
        DropCoinVisual(coinValue);
        bool isBossHull = IsBoss;
        RunSkills.Instance?.AddExp(isBossHull ? 10 : 1, transform.position);
        OnEnemyDied?.Invoke(this);

        // VFX: nổ theo kích thước quái; Boss nổ to hơn + rung camera mạnh.
        VfxSpawner.SpawnExplosion(
            transform.position,
            isBossHull ? 2.4f : 1f,
            isBossHull ? new Color(1f, 0.4f, 0.15f, 1f) : (Color?)null);
        CameraShake.Play(isBossHull ? 0.75f : 0.12f);
        // Handheld.Vibrate rung cố định ~0.4s: rung mỗi lần hạ quái thường biến chuỗi hạ
        // liên tiếp thành một cơn rung dài -> chỉ rung khi hạ Boss.
        if (isBossHull)
        {
            Haptics.Heavy();
            HitStop.Play(0.12f);
        }

        if (AudioManager.Instance != null && AudioManager.Instance.enemyExplodeSFX != null)
            AudioManager.Instance.PlaySFXAt(AudioManager.Instance.enemyExplodeSFX, transform.position);

        if (GameManager.Instance != null)
        {
            // Combo đang giữ nhân điểm hạ quái (x1 → x3).
            GameManager.Instance.AddScore(Mathf.RoundToInt(scoreValue * ComboFx.ScoreMultiplier));
            GameManager.Instance.AddEnemyDefeated(this);
        }

        Despawn();
    }

    /// <summary>
    /// Tạo một đồng xu rơi ra tại vị trí quái chết (nạp prefab Coin từ Resources).
    /// Coin chỉ được cộng khi Player thật sự nhặt (CoinDrop.OnTriggerEnter2D).
    /// </summary>
    private void DropCoinVisual(int value)
    {
        if (value <= 0)
            return;

        CoinDrop.Spawn(transform.position, value);
    }

    /// <summary>
    /// Xác suất rơi item tăng đạn (gắn thêm power-up khi quái chết):
    /// - Boss: tối thiểu 60% (thưởng phải đáng giá).
    /// - Quái thường: xác suất cơ bản tăng theo độ trâu bệnh, nhưng chặn trần 15%.
    /// Nếu trúng xác suất thì tạo prefab power-up tại vị trí quái.
    /// </summary>
    private void TryDropPowerUp()
    {
        bool isBoss = IsBoss;
        float chance = Mathf.Clamp01(bulletUpgradeDropChance);
        if (isBoss)
        {
            // Keep boss rewards meaningful without guaranteeing a drop from every stage boss.
            chance = Mathf.Max(chance, 0.6f);
        }
        else
        {
            if ((enemyName != null && enemyName.Contains("Elite")) || maxHealth >= 15)
                chance *= 1.6f;
            else if (maxHealth >= 8)
                chance *= 1.35f;

            chance = Mathf.Min(chance, 0.15f);
        }

        PlayerController player = PlayerController.Instance;
        bool playerHurt = player != null && !player.IsDowned && player.CurrentHealth < player.MaxHealth;

        BulletUpgradeItem.PickupKind kind;
        if (Random.value < chance)
        {
            // Đạn đã tối đa mà tàu đang mất máu -> rơi hồi máu thay vì món vô dụng.
            bool firepowerMaxed = player != null && player.CurrentBulletLevel >= player.MaxBulletLevel;
            kind = firepowerMaxed && playerHurt ? BulletUpgradeItem.PickupKind.Repair : BulletUpgradeItem.PickupKind.Firepower;
        }
        // Wave tắt rơi đồ (dropChance = 0, vd: hướng dẫn) thì cũng không rơi hồi máu.
        else if (playerHurt && !isBoss && bulletUpgradeDropChance > 0f &&
                 Random.value < RepairDropChance(maxHealth))
        {
            kind = BulletUpgradeItem.PickupKind.Repair;
        }
        else
        {
            return;
        }

        GameObject prefabToSpawn = bulletUpgradePrefab;
        if (prefabToSpawn == null)
        {
            if (fallbackPowerUpPrefab == null)
                fallbackPowerUpPrefab = Resources.Load<GameObject>("Prefabs/PowerUp_Bullet");
            prefabToSpawn = fallbackPowerUpPrefab;
        }

        if (prefabToSpawn == null)
            return;

        GameObject drop = BulletPool.Instance.Spawn(prefabToSpawn, transform.position, Quaternion.identity, 2);
        if (drop == null)
            return;
        if (drop.TryGetComponent(out BulletUpgradeItem item))
            item.SetKind(kind);
    }

    /// <summary>
    /// Xác suất rơi hồi máu khi tàu đang mất máu: quái thường 2.5%, quái trâu cao hơn.
    /// Đủ để hồi phục sau vài lần trúng đạn mà không làm mất ý nghĩa của Revive.
    /// </summary>
    private static float RepairDropChance(int enemyMaxHealth)
    {
        if (enemyMaxHealth >= 15) return 0.06f;
        if (enemyMaxHealth >= 8) return 0.04f;
        return 0.025f;
    }
}
