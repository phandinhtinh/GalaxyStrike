using UnityEngine;

/// <summary>
/// Vật phẩm rơi ra khi tiêu diệt quái: mặc định tăng số lượng đạn (+1 Bullet Upgrade),
/// hoặc ở dạng <see cref="PickupKind.Repair"/> thì hồi 1 máu (dùng chung prefab, nhuộm xanh lá).
/// Trôi xuống, đung đưa và tự huỷ khi ra khỏi màn hình hoặc khi được nhặt.
/// </summary>
public class BulletUpgradeItem : MonoBehaviour
{
    public enum PickupKind { Firepower, Repair }

    public static readonly Color RepairTint = new Color(0.45f, 1f, 0.5f, 1f);

    private PickupKind kind = PickupKind.Firepower;

    /// <summary>Đổi loại vật phẩm ngay sau khi tạo (Repair sẽ được nhuộm màu riêng).</summary>
    public void SetKind(PickupKind newKind)
    {
        kind = newKind;
        if (kind != PickupKind.Repair)
            return;

        foreach (SpriteRenderer sr in renderers)
            sr.color = RepairTint;
    }

    [Header("Fall Settings")]
    [SerializeField] private float fallSpeed = 2.5f;
    [SerializeField] private float swayAmplitude = 0.6f;
    [SerializeField] private float swayFrequency = 3f; 
    [SerializeField] private float rotateSpeed = 90f;
    [SerializeField] private float bottomDespawnY = -6.5f;

    [Header("Audio")]
    [SerializeField] private AudioClip pickupSFX;

    private float spawnX;
    private bool isActive = true;

    // Magnet: khi true, đường bay mặc định bị tắt để PlayerEquipment điều khiển vị trí.
    private bool isBeingAttracted;

    /// <summary>
    /// Bật/tắt chế độ bị hút. Khi bị hút, vật phẩm ngừng trôi xuống
    /// để bán kính nam châm kéo thẳng về Player.
    /// </summary>
    public void SetBeingAttracted(bool attracted)
    {
        isBeingAttracted = attracted;
    }

    private SpriteRenderer[] renderers;
    private Color[] baseColors;

    private void Awake()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseColors[i] = renderers[i].color;
    }

    /// <summary>
    /// Reset khi lấy từ BulletPool (pool đặt vị trí trước SetActive): ghi lại X để đung đưa
    /// quanh cột gốc, trả màu gốc (lần trước có thể là Repair).
    /// </summary>
    private void OnEnable()
    {
        spawnX = transform.position.x;
        isActive = true;
        isBeingAttracted = false;
        kind = PickupKind.Firepower;
        for (int i = 0; i < renderers.Length; i++) renderers[i].color = baseColors[i];
    }

    /// <summary>
    /// Mỗi frame: trôi xuống, đung đưa ngang, tự xoay; ra khỏi đáy màn thì tự huỷ.
    /// Đang bị hút (Magnet) thì bỏ qua vì PlayerEquipment đang điều khiển vị trí.
    /// </summary>
    private void Update()
    {
        if (!isActive || isBeingAttracted)
            return;

        // 1. Trôi dần xuống phía dưới màn hình
        Vector3 position = transform.position;
        position += Vector3.down * fallSpeed * Time.deltaTime;

        // 2. Đung đưa nhẹ theo hình sin để tạo hiệu ứng vật phẩm bay lơ lửng đẹp mắt
        position.x = spawnX + Mathf.Sin(Time.time * swayFrequency) * swayAmplitude;
        transform.position = position;

        // 3. Tự xoay nhẹ quanh trục
        transform.Rotate(0, 0, rotateSpeed * Time.deltaTime);

        // 4. Tự hủy khi trôi hết màn hình phía dưới để giải phóng bộ nhớ
        if (position.y <= bottomDespawnY)
        {
            BulletPool.Release(gameObject);
        }
    }

    /// <summary>
    /// Va chạm player: tăng số tia đạn cho tàu (+1, có giới hạn), phát âm thanh
    /// (dùng pickupSFX riêng, không có thì dùng tiếng coin) rồi tự huỷ.
    /// </summary>
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isActive)
            return;

        if (collision.CompareTag("Player"))
        {
            isActive = false;

            PlayerController player = collision.GetComponent<PlayerController>();
            if (player != null && kind == PickupKind.Repair)
            {
                bool healed = player.CurrentHealth < player.MaxHealth;
                player.SetHealth(player.CurrentHealth + 1);
                BattleFeedbackHUD.Instance?.ShowNotice(healed ? "HULL REPAIRED" : "HULL FULL",
                    "HULL " + player.CurrentHealth + " / " + player.MaxHealth,
                    RepairTint);
            }
            else if (player != null)
            {
                int previousLevel = player.CurrentBulletLevel;
                player.UpgradeBulletCount(1);
                bool upgraded = player.CurrentBulletLevel > previousLevel;
                BattleFeedbackHUD.Instance?.ShowNotice(upgraded ? "FIREPOWER UP" : "FIREPOWER MAX",
                    "WEAPON LEVEL " + player.CurrentBulletLevel + " / " + player.MaxBulletLevel,
                    new Color(0.2f, 1f, 0.8f));
            }

            // Phát âm thanh nhặt vật phẩm (không gán pickupSFX thì dùng tiếng power-up riêng,
            // trước đây dùng tạm tiếng coin nên không phân biệt được với nhặt tiền).
            if (pickupSFX != null && AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(pickupSFX);
            else
                AudioManager.Play(SfxCue.PowerUp);

            // "Juice": flash nhẹ camera + tia lửa xanh tại chỗ nhặt.
            CameraShake.Play(0.08f);
            VfxSpawner.SpawnPickup(transform.position, true);

            BulletPool.Release(gameObject);
        }
    }
}
