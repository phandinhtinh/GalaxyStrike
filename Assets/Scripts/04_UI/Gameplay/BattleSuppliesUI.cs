using System.Collections;
using System.Collections.Generic;
using GalaxyStrike.Data;
using GalaxyStrike.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static RunSkillUI;
using SkillId = GalaxyStrike.Data.RunSkillCatalog.Id;

/// <summary>
/// "Battle Supplies": hạ mini-boss giữa màn thì mở vòng quay 16 ô quanh hình tàu,
/// quay lần lượt ra <see cref="RewardCount"/> nâng cấp miễn phí, hiện danh sách rồi bấm Confirm
/// để nhận. Dừng game khi mở; chạy theo thời gian thật. Chạm màn hình để quay nhanh.
/// </summary>
public sealed class BattleSuppliesUI : MonoBehaviour
{
    private const int RewardCount = 3;
    private const int Ring = 16;                // viền lưới 5x5
    private const float Cell = 150f, CellGap = 10f;
    private static readonly Color CellColor = new Color(0.1f, 0.13f, 0.25f, 0.95f);
    private static readonly Color CellLit = new Color(1f, 0.82f, 0.25f, 1f);
    private static readonly Color WeaponTint = new Color(1f, 0.55f, 0.15f);
    private static readonly Color StatTint = new Color(0.2f, 0.75f, 1f);

    private RunSkills skills;
    private RunSkillArtSO art;
    private GameObject overlay;
    private readonly List<Image> cells = new List<Image>();
    private readonly List<Image> cellIcons = new List<Image>();
    private readonly List<GameObject> rows = new List<GameObject>();
    private Image center;
    private Button confirm;
    private List<SkillId> rewards;
    private bool isOpen, fast;

    public static void Create(RunSkills owner)
    {
        var go = new GameObject("BattleSuppliesUI", typeof(RectTransform));
        go.AddComponent<BattleSuppliesUI>().Build(owner);
    }

    private void Build(RunSkills owner)
    {
        skills = owner;
        art = RunSkillArtSO.Load();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 455;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0f;
        gameObject.AddComponent<GraphicRaycaster>();

        RectTransform safe = Rect(transform, "Safe");
        Anchor(safe, Vector2.zero, Vector2.one);
        safe.gameObject.AddComponent<SafeAreaFitter>();

        RectTransform root = Rect(safe, "Supplies_Overlay");
        Anchor(root, Vector2.zero, Vector2.one);
        root.offsetMin = new Vector2(-400f, -400f);
        root.offsetMax = new Vector2(400f, 400f);
        overlay = root.gameObject;
        overlay.AddComponent<Image>().color = new Color(0.01f, 0.02f, 0.07f, 0.9f);
        // Chạm bất kỳ đâu: quay nhanh.
        overlay.AddComponent<Button>().onClick.AddListener(() => fast = true);

        TextMeshProUGUI title = Text(root, "BATTLE SUPPLIES\n<size=50%>MINI-BOSS DEFEATED</size>", 80f, new Color(1f, 0.85f, 0.25f));
        Place(title.rectTransform, new Vector2(0f, 700f), new Vector2(1000f, 200f));

        // 16 ô viền lưới 5x5, đi theo chiều kim đồng hồ từ góc trên trái.
        const float Step = Cell + CellGap;
        var grid = new List<Vector2>();
        for (int x = 0; x < 5; x++) grid.Add(new Vector2(x, 0));
        for (int y = 1; y < 5; y++) grid.Add(new Vector2(4, y));
        for (int x = 3; x >= 0; x--) grid.Add(new Vector2(x, 4));
        for (int y = 3; y >= 1; y--) grid.Add(new Vector2(0, y));
        const float GridCenterY = 220f;
        foreach (Vector2 g in grid)
        {
            Image cell = AddImage(root, "Cell_" + cells.Count, CellColor);
            Place(cell.rectTransform, new Vector2((g.x - 2f) * Step, GridCenterY - (g.y - 2f) * Step), new Vector2(Cell, Cell));
            Image icon = AddImage(cell.transform, "Icon", Color.white);
            icon.preserveAspect = true;
            Place(icon.rectTransform, Vector2.zero, new Vector2(Cell - 26f, Cell - 26f));
            cells.Add(cell);
            cellIcons.Add(icon);
        }

        Image centerBack = AddImage(root, "Center", new Color(0.18f, 0.12f, 0.35f, 1f));
        Place(centerBack.rectTransform, new Vector2(0f, GridCenterY), new Vector2(Step * 3f - CellGap, Step * 3f - CellGap));
        center = AddImage(centerBack.transform, "Ship", Color.white);
        center.preserveAspect = true;
        Place(center.rectTransform, Vector2.zero, new Vector2(300f, 300f));

        for (int i = 0; i < RewardCount; i++)
        {
            Image row = AddImage(root, "Reward_" + i, new Color(0.08f, 0.1f, 0.2f, 0.95f));
            Place(row.rectTransform, new Vector2(0f, -470f - i * 130f), new Vector2(900f, 118f));
            Image icon = AddImage(row.transform, "Icon", Color.white);
            icon.preserveAspect = true;
            Place(icon.rectTransform, new Vector2(-385f, 0f), new Vector2(96f, 96f));
            TextMeshProUGUI name = Text(row.transform, "", 34f, new Color(1f, 0.85f, 0.25f), "Name");
            name.alignment = TextAlignmentOptions.MidlineLeft;
            Place(name.rectTransform, new Vector2(60f, 22f), new Vector2(680f, 44f));
            TextMeshProUGUI desc = Text(row.transform, "", 28f, Color.white, "Desc");
            desc.fontStyle = FontStyles.Normal;
            desc.alignment = TextAlignmentOptions.MidlineLeft;
            Place(desc.rectTransform, new Vector2(60f, -22f), new Vector2(680f, 44f));
            rows.Add(row.gameObject);
        }

        confirm = AddButton(root, "Confirm", new Color(1f, 0.7f, 0.15f));
        Place(confirm.image.rectTransform, new Vector2(0f, -900f), new Vector2(420f, 120f));
        Anchor(Text(confirm.transform, "CONFIRM", 46f, Color.white).rectTransform, Vector2.zero, Vector2.one);
        confirm.onClick.AddListener(Confirm);

        PopupTransition.Attach(overlay);
        overlay.SetActive(false);
    }

    private void Update()
    {
        if (skills == null) { Destroy(gameObject); return; }

        if (GameManager.Instance != null && GameManager.Instance.IsRoundOver)
        {
            if (overlay.activeSelf) overlay.SetActive(false);
            isOpen = false;
            return;
        }

        // Bảng chọn thẻ đang mở thì timeScale = 0, nên hai bảng không chồng lên nhau.
        PlayerController player = PlayerController.Instance;
        if (!isOpen && skills.PendingSupplies > 0 && Time.timeScale > 0f && player != null && !player.IsDowned)
            Open();
    }

    private void Open()
    {
        rewards = skills.RollSupplies(RewardCount);
        if (rewards.Count == 0)
        {
            // Đã max hết: thưởng hồi 1 máu thay thế.
            skills.ConsumeSupply();
            PlayerController.Instance?.SetHealth(PlayerController.Instance.CurrentHealth + 1);
            return;
        }

        isOpen = true;
        fast = false;
        Time.timeScale = 0f;
        SpriteRenderer hull = PlayerController.Instance != null ? PlayerController.Instance.GetComponent<SpriteRenderer>() : null;
        center.sprite = hull != null ? hull.sprite : null;
        center.enabled = center.sprite != null;
        foreach (GameObject row in rows) row.SetActive(false);
        confirm.gameObject.SetActive(false);
        FillCells();
        overlay.SetActive(true);
        AudioManager.Play(SfxCue.Reward);
        StartCoroutine(Spin());
    }

    /// <summary>Ô trang trí: icon ngẫu nhiên từ các kỹ năng thường.</summary>
    private void FillCells()
    {
        var pool = new List<SkillId>();
        foreach (RunSkillCatalog.Skill skill in RunSkillCatalog.All)
            if (skill.IsCore) pool.Add(skill.Id);
        for (int i = 0; i < Ring; i++)
        {
            SetIcon(cellIcons[i], pool[Random.Range(0, pool.Count)]);
            cells[i].color = CellColor;
        }
    }

    private IEnumerator Spin()
    {
        int at = Random.Range(0, Ring);
        for (int r = 0; r < rewards.Count; r++)
        {
            // Đích cách vị trí hiện tại ≥ 1.5 vòng; đặt icon phần thưởng vào ô đích.
            int steps = Ring + Ring / 2 + Random.Range(0, Ring);
            int target = (at + steps) % Ring;
            SetIcon(cellIcons[target], rewards[r]);

            for (int s = 1; s <= steps; s++)
            {
                cells[at].color = CellColor;
                at = (at + 1) % Ring;
                cells[at].color = CellLit;
                AudioManager.Play(SfxCue.Hit);
                // Chậm dần về cuối vòng.
                float t = s / (float)steps;
                yield return new WaitForSecondsRealtime(fast ? 0.01f : Mathf.Lerp(0.03f, 0.22f, t * t));
            }

            ShowReward(r);
            AudioManager.Play(SfxCue.PowerUp);
            yield return new WaitForSecondsRealtime(fast ? 0.05f : 0.45f);
        }
        confirm.gameObject.SetActive(true);
    }

    private void ShowReward(int index)
    {
        SkillId id = rewards[index];
        RunSkillCatalog.Skill skill = RunSkillCatalog.Get(id);
        // Cấp sẽ nhận = cấp hiện có + số lần đã trúng trước đó trong lượt này.
        int next = skills.Level(id) + 1;
        for (int i = 0; i < index; i++)
            if (rewards[i] == id) next++;

        Transform row = rows[index].transform;
        SetIcon(row.Find("Icon").GetComponent<Image>(), id);
        row.Find("Name").GetComponent<TextMeshProUGUI>().text = next == 1 ? $"{skill.Name}  <color=#FF5A5A>NEW</color>" : $"{skill.Name}  LV {next}";
        row.Find("Desc").GetComponent<TextMeshProUGUI>().text = skill.Levels[Mathf.Min(next, skill.MaxLevel) - 1];
        rows[index].SetActive(true);
    }

    private void SetIcon(Image image, SkillId id)
    {
        RunSkillCatalog.Skill skill = RunSkillCatalog.Get(id);
        Sprite sprite = art != null ? (art.Icon(id) ?? (skill.Requires != null ? art.Icon(skill.Requires.Value) : null)) : null;
        image.sprite = sprite;
        bool weaponLook = skill.IsWeapon || skill.Requires != null;
        image.color = sprite != null ? Color.white : (weaponLook ? WeaponTint : StatTint);
    }

    private void Confirm()
    {
        if (!isOpen) return;
        isOpen = false;
        overlay.SetActive(false);
        Time.timeScale = 1f;
        skills.ConsumeSupply();
        foreach (SkillId id in rewards)
            skills.Choose(id, free: true);
    }
}
