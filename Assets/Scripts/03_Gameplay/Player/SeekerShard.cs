using UnityEngine;

/// <summary>
/// Mảnh truy đuổi của kỹ năng SEEKER SHARDS: bay lên, rẽ dần về quái còn sống gần nhất,
/// chạm là gây sát thương rồi biến mất. Hết giờ thì tự huỷ.
/// </summary>
// shortcut: Instantiate/Destroy thay vì pool, vì mỗi đợt chỉ vài mảnh; chuyển sang BulletPool nếu profiler thấy GC.
public sealed class SeekerShard : MonoBehaviour
{
    private const float Speed = 7.5f, TurnDegPerSec = 520f, Lifetime = 3f, HitRadius = 0.4f;

    private int damage, hitsLeft;
    private float age;
    private Enemy target, lastHit;

    /// <param name="pierce">Số quái trúng được trước khi biến mất.</param>
    public static void Launch(Vector3 position, float angleDeg, int damage, int pierce, Sprite sprite, int sortingLayerId, int sortingOrder, Color color)
    {
        var go = new GameObject("SeekerShard");
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angleDeg));
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = sortingOrder;
        SeekerShard shard = go.AddComponent<SeekerShard>();
        shard.damage = damage;
        shard.hitsLeft = Mathf.Max(1, pierce);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age >= Lifetime) { Destroy(gameObject); return; }

        if (target == null || target.IsDead || !target.gameObject.activeInHierarchy)
            target = Nearest();

        // Sprite hướng mũi lên (trục up) như đạn người chơi.
        if (target != null)
        {
            Vector2 to = target.transform.position - transform.position;
            if (to.sqrMagnitude <= HitRadius * HitRadius)
            {
                PlayerController player = PlayerController.Instance;
                target.TakeDamage(player != null ? player.RollCrit(damage) : damage, transform.position);
                if (--hitsLeft <= 0) { Destroy(gameObject); return; }
                lastHit = target;
                target = Nearest(); // xuyên qua, tìm quái kế tiếp
                if (target == null) { transform.position += transform.up * (Speed * dt); return; }
                to = target.transform.position - transform.position;
            }
            float want = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg - 90f;
            float angle = Mathf.MoveTowardsAngle(transform.eulerAngles.z, want, TurnDegPerSec * dt);
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
        transform.position += transform.up * (Speed * dt);
    }

    private Enemy Nearest()
    {
        Enemy best = null;
        float bestSq = float.MaxValue;
        Camera cam = Camera.main;
        foreach (Enemy enemy in Enemy.ActiveEnemies)
        {
            if (enemy == null || enemy.IsDead || enemy == lastHit) continue;
            if (cam != null && cam.WorldToViewportPoint(enemy.transform.position).y > 1f) continue;
            float sq = (enemy.transform.position - transform.position).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = enemy; }
        }
        return best;
    }
}
