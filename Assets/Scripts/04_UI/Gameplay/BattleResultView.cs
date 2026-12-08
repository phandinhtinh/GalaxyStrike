using System.Collections;
using System.Collections.Generic;
using GalaxyStrike.Data;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using SkillId = GalaxyStrike.Data.RunSkillCatalog.Id;

/// <summary>
/// Bảng kết quả trận "Battle Victory" / "Battle Defeat", dựng sẵn trong GameScene (sửa được trong editor) hoặc bằng code
/// trên panel Victory/GameOver: huy hiệu + tàu, Chapter, số wave trong khung lục giác,
/// sao, số quái đã hạ, phần thưởng, thời gian (thắng) hoặc kỹ năng gợi ý (thua) và nút Confirm.
/// </summary>
public sealed class BattleResultView : MonoBehaviour
{
    public struct Data
    {
        public bool victory;
        public int chapter;
        public int wave;
        public int stars;
        public int kills;
        public int coins;
        public int exp;
        public int gems;
        public float clearSeconds;
    }

    // Khung thiết kế dọc 1080x1920, thu phóng cho vừa màn hình thật.
    private static readonly Vector2 Design = new Vector2(1080f, 1920f);
    private static readonly Color Ink = new Color(0.07f, 0.07f, 0.1f, 1f);
    private static readonly Color PanelGrey = new Color(0.22f, 0.22f, 0.27f, 0.97f);
    private static readonly Color BarDark = new Color(0.12f, 0.12f, 0.16f, 1f);

    [SerializeField] private RectTransform root;
    private TMP_FontAsset font;
    private BattleResultArtSO art;
    private Material outlineMat;

    /// <summary>
    /// Ẩn nội dung cũ của <paramref name="panel"/> (trừ <paramref name="keep"/>) rồi hiện bảng kết quả.
    /// Bảng đã dựng sẵn trong scene (xem <see cref="Create"/>) thì chỉ đổ số liệu vào; chưa có thì dựng bằng code.
    /// Có <paramref name="secondLabel"/> thì hiện nút xanh (Replay / Next Level) cạnh nút Confirm.
    /// </summary>
    public static BattleResultView Show(GameObject panel, Data data, UnityAction onConfirm, Transform keep = null,
        string secondLabel = null, UnityAction onSecond = null)
    {
        if (keep != null)
            keep.SetParent(panel.transform, true); // tách khỏi khung cũ để khung cũ ẩn được
        BattleResultView view = null;
        foreach (Transform child in panel.transform)
        {
            if (view == null && child.TryGetComponent(out BattleResultView v)) view = v;
            else if (keep == null || !keep.IsChildOf(child)) child.gameObject.SetActive(false);
        }
        if (view == null) view = Create(panel, data.victory);
        view.gameObject.SetActive(true);
        view.transform.SetAsLastSibling();
        view.Bind(data, onConfirm, secondLabel, onSecond);
        return view;
    }

    /// <summary>Dựng khung bảng (số liệu mẫu) dưới <paramref name="panel"/>; editor gọi để lưu sẵn vào scene.</summary>
    public static BattleResultView Create(GameObject panel, bool victory, Material outline = null)
    {
        TMP_Text anyText = panel.GetComponentInChildren<TMP_Text>(true);
        var go = new GameObject("BattleResult", typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(panel.transform, false);
        Stretch(rect);
        var view = go.AddComponent<BattleResultView>();
        view.font = anyText != null ? anyText.font : TMP_Settings.defaultFontAsset;
        view.art = BattleResultArtSO.Load();
        view.outlineMat = outline;
        view.Build(victory);
        view.FitScale(1f);
        return view;
    }

    private void Build(bool victory)
    {
        Image dim = Img("Dim", (RectTransform)transform, null, Vector2.zero, Vector2.zero);
        Stretch(dim.rectTransform);
        dim.color = new Color(0f, 0f, 0.05f, 0.72f);
        dim.raycastTarget = true; // chặn bấm xuyên xuống gameplay

        root = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(transform, false);
        root.sizeDelta = Design;

        // Khung xám tối
        Image panel = Img("Panel", root, art?.panel, new Vector2(0f, -90f), new Vector2(990f, 1130f));
        if (panel.sprite == null) panel.color = PanelGrey;
        else panel.type = Image.Type.Sliced;

        // Huy hiệu + dải băng tiêu đề, tàu của người chơi đứng phía trên
        Sprite header = art == null ? null : victory ? art.victoryHeader : art.defeatHeader;
        if (header != null)
            Img("Header", root, header, new Vector2(0f, 470f), new Vector2(1060f, 560f)).preserveAspect = true;
        else
            Text("Title", root, victory ? "Battle Victory" : "Battle Defeat", new Vector2(0f, 420f), new Vector2(900f, 120f), 86f,
                victory ? new Color(1f, 0.85f, 0.3f) : new Color(0.75f, 0.7f, 1f));

        Image shipImg = Img("Ship", root, ShipSprite(), new Vector2(0f, 640f), new Vector2(230f, 230f));
        shipImg.preserveAspect = true;
        if (!victory) shipImg.color = new Color(0.75f, 0.75f, 0.85f, 1f);

        // Chapter + số wave trong khung lục giác
        Text("Chapter", root, "Chapter 1", new Vector2(0f, 245f), new Vector2(600f, 70f), 52f, Color.white);
        Image hex = Img("Hex", root, art == null ? null : victory ? art.hexVictory : art.hexDefeat,
            new Vector2(0f, 120f), new Vector2(210f, 210f));
        hex.preserveAspect = true;
        if (hex.sprite == null) hex.color = victory ? new Color(0.9f, 0.35f, 0.3f) : new Color(0.25f, 0.25f, 0.3f);
        Text("WaveNumber", hex.rectTransform, "10", new Vector2(0f, 8f), new Vector2(200f, 140f), 110f, new Color(1f, 0.93f, 0.55f));
        Text("WaveLabel", root, "Wave", new Vector2(0f, 20f), new Vector2(300f, 60f), 44f, Color.white);

        VictoryStars.Create(root, new Vector2(0f, -55f)).transform.localScale = Vector3.one * 0.85f;

        // Số quái đã hạ
        RectTransform kills = Bar("Kills", new Vector2(0f, -150f), new Vector2(900f, 92f));
        Image skull = Img("Icon", kills, art?.killIcon, new Vector2(-300f, 0f), new Vector2(64f, 64f));
        skull.preserveAspect = true;
        if (skull.sprite == null) skull.enabled = false;
        Text("Label", kills, "Defeat the Enemy", new Vector2(-110f, 0f), new Vector2(320f, 80f), 36f, Color.white);
        Text("Value", kills, "0", new Vector2(200f, 0f), new Vector2(260f, 80f), 52f, Color.white);

        // Phần thưởng: Coin, EXP, Gem (Gem chỉ hiện khi có)
        RectTransform title = Bar("RewardsTitle", new Vector2(0f, -250f), new Vector2(900f, 74f));
        Text("Label", title, "Rewards", Vector2.zero, new Vector2(600f, 70f), 46f, Color.white);
        Image box = Img("RewardsBox", root, null, new Vector2(0f, -400f), new Vector2(900f, 220f));
        box.color = new Color(0.3f, 0.3f, 0.36f, 1f);
        RewardTile(box.rectTransform, "Coin", art?.coinIcon, new Vector2(-170f, 0f), null);
        RewardTile(box.rectTransform, "Exp", art?.expIcon, Vector2.zero, "EXP");
        RewardTile(box.rectTransform, "Gem", art?.gemIcon, new Vector2(170f, 0f), null);

        Text("ClearTime", root, "Clear Time: 00:00", new Vector2(0f, -560f), new Vector2(700f, 70f), 42f, Color.white)
            .gameObject.SetActive(victory);
        RectTransform rec = Bar("Recommended", new Vector2(0f, -570f), new Vector2(900f, 120f));
        Text("Label", rec, "Recommended\nSkills :", new Vector2(-200f, 0f), new Vector2(300f, 100f), 32f, Color.white);
        List<Sprite> picks = RecommendedPicks();
        for (int i = 0; i < 2; i++)
            Img("Skill" + i, rec, i < picks.Count ? picks[i] : null, new Vector2(60f + i * 115f, 0f), new Vector2(100f, 100f)).preserveAspect = true;
        rec.gameObject.SetActive(!victory);

        // Nút Confirm (một mình thì ở giữa; có nút thứ hai thì chia đôi hàng)
        ActionButton("Confirm", "Confirm", art?.confirmButton, new Color(1f, 0.78f, 0.15f), new Vector2(-230f, -760f));
        ActionButton("Second", victory ? "Next Level" : "Replay", art?.secondaryButton, new Color(0.2f, 0.55f, 1f), new Vector2(230f, -760f));
    }

    /// <summary>Đổ số liệu trận vào bảng (dựng sẵn hoặc vừa dựng). Phần nào đã bị xoá trong scene thì bỏ qua.</summary>
    private void Bind(Data d, UnityAction onConfirm, string secondLabel, UnityAction onSecond)
    {
        Sprite ship = ShipSprite();
        Image shipImg = Get<Image>("Ship");
        if (shipImg != null) { if (ship != null) shipImg.sprite = ship; shipImg.enabled = shipImg.sprite != null; }

        SetText("Chapter", $"Chapter {d.chapter}");
        SetText("Hex/WaveNumber", d.wave.ToString());
        SetText("Kills/Value", d.kills.ToString("N0"));
        Get<VictoryStars>("Victory_Stars")?.Play(d.victory ? d.stars : 0);

        SetText("RewardsBox/Coin/Amount", $"+{d.coins:N0}");
        SetText("RewardsBox/Exp/Amount", $"+{d.exp:N0}");
        SetText("RewardsBox/Gem/Amount", $"+{d.gems:N0}");
        var tiles = new List<Transform>();
        foreach (string n in new[] { "Coin", "Exp", "Gem" })
        {
            Transform t = root.Find("RewardsBox/" + n);
            if (t == null) continue;
            t.gameObject.SetActive(n != "Gem" || d.gems > 0);
            if (t.gameObject.activeSelf) tiles.Add(t);
        }
        for (int i = 0; i < tiles.Count; i++)
            ((RectTransform)tiles[i]).anchoredPosition = new Vector2((i - (tiles.Count - 1) * 0.5f) * 170f, 0f);

        int s = Mathf.Max(0, Mathf.FloorToInt(d.clearSeconds));
        SetText("ClearTime", $"Clear Time: {s / 60:00}:{s % 60:00}");
        Get<RectTransform>("ClearTime")?.gameObject.SetActive(d.victory);

        Transform rec = root.Find("Recommended");
        if (rec != null)
        {
            List<Sprite> picks = d.victory ? new List<Sprite>() : RecommendedPicks();
            for (int i = 0; i < 2; i++)
            {
                Image icon = Get<Image>("Recommended/Skill" + i);
                if (icon == null) continue;
                icon.gameObject.SetActive(i < picks.Count);
                if (i < picks.Count) icon.sprite = picks[i];
            }
            rec.gameObject.SetActive(picks.Count > 0);
        }

        bool two = !string.IsNullOrEmpty(secondLabel);
        Button confirm = Get<Button>("Confirm");
        Button second = Get<Button>("Second");
        var group = new List<Button>();
        if (confirm != null)
        {
            confirm.gameObject.SetActive(true);
            group.Add(confirm);
            Vector2 p = confirm.GetComponent<RectTransform>().anchoredPosition;
            confirm.GetComponent<RectTransform>().anchoredPosition = new Vector2(two ? -230f : 0f, p.y);
            Wire(confirm, onConfirm, group);
        }
        if (second != null)
        {
            second.gameObject.SetActive(two);
            if (two)
            {
                group.Add(second);
                SetText("Second/Label", secondLabel);
                Wire(second, onSecond, group);
            }
        }

        // Bấm dòng "Recommended Skills" -> về Home và mở Skill Lab để mở khoá/nâng kỹ năng đó.
        if (rec != null && rec.gameObject.activeSelf && rec.TryGetComponent(out Image recImage))
        {
            recImage.raycastTarget = true;
            Button recButton = rec.GetComponent<Button>();
            if (recButton == null) recButton = rec.gameObject.AddComponent<Button>();
            group.Add(recButton);
            Wire(recButton, () =>
            {
                GalaxyStrike.UI.Home.SkillLabPanelUI.OpenOnHomeLoad = true;
                onConfirm?.Invoke();
            }, group);
        }

        if (isActiveAndEnabled) StartCoroutine(PopIn());
    }

    /// <summary>
    /// Đang mời hồi sinh: ẩn Confirm / Replay và dòng kỹ năng gợi ý để nhường chỗ cho nút Revive / Watch Ad / Skip.
    /// Lần <see cref="Show"/> kế tiếp (khi bỏ qua hồi sinh) tự bật lại.
    /// </summary>
    public void SetReviveMode(bool reviving)
    {
        foreach (string path in new[] { "Confirm", "Second", "Recommended" })
        {
            Transform t = root != null ? root.Find(path) : null;
            if (t != null && reviving) t.gameObject.SetActive(false);
        }
    }

    private static void Wire(Button button, UnityAction onClick, List<Button> group)
    {
        button.interactable = true;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            foreach (Button b in group) b.interactable = false; // khoá cả hàng để không chuyển cảnh hai lần
            onClick?.Invoke();
        });
    }

    private T Get<T>(string path) where T : Component
    {
        Transform t = root != null ? root.Find(path) : null;
        return t != null ? t.GetComponent<T>() : null;
    }

    private void SetText(string path, string value)
    {
        TMP_Text t = Get<TMP_Text>(path);
        if (t != null) t.text = value;
    }

    /// <summary>Nút hành động; sự kiện bấm được gắn ở <see cref="Bind"/>.</summary>
    private void ActionButton(string name, string label, Sprite sprite, Color fallback, Vector2 pos)
    {
        Image img = Img(name, root, sprite, pos, new Vector2(430f, 140f));
        if (img.sprite == null) img.color = fallback;
        else img.type = Image.Type.Sliced;
        img.raycastTarget = true;
        img.gameObject.AddComponent<Button>();
        Text("Label", img.rectTransform, label, new Vector2(0f, 6f), new Vector2(400f, 120f), 58f, Color.white);
    }

    /// <summary>Thua: gợi ý 2 vũ khí chưa lấy trong trận (Missile, Drone, ... là 5 Id đầu).</summary>
    private static List<Sprite> RecommendedPicks()
    {
        var picks = new List<Sprite>();
        RunSkillArtSO skillArt = RunSkillArtSO.Load();
        if (skillArt == null)
            return picks;
        for (int i = 0; i <= (int)SkillId.Lightning && picks.Count < 2; i++)
        {
            var id = (SkillId)i;
            if (RunSkills.Instance != null && RunSkills.Instance.Level(id) > 0) continue;
            if (skillArt.Icon(id) != null) picks.Add(skillArt.Icon(id));
        }
        return picks;
    }

    private void RewardTile(RectTransform parent, string name, Sprite icon, Vector2 pos, string fallbackLabel)
    {
        Image tile = Img(name, parent, art?.rewardTile, pos, new Vector2(150f, 150f));
        if (tile.sprite == null) tile.color = new Color(0.25f, 0.45f, 0.9f);
        if (icon != null)
            Img("Icon", tile.rectTransform, icon, new Vector2(0f, 10f), new Vector2(100f, 100f)).preserveAspect = true;
        else if (fallbackLabel != null)
            Text("Icon", tile.rectTransform, fallbackLabel, new Vector2(0f, 14f), new Vector2(140f, 80f), 44f, Color.white);
        TextMeshProUGUI t = Text("Amount", tile.rectTransform, "+0", new Vector2(8f, -50f), new Vector2(134f, 48f), 40f, Color.white);
        t.alignment = TextAlignmentOptions.Right;
    }

    private RectTransform Bar(string name, Vector2 pos, Vector2 size)
    {
        Image bar = Img(name, root, art?.rowBar, pos, size);
        if (bar.sprite == null) bar.color = BarDark;
        else bar.type = Image.Type.Sliced;
        return bar.rectTransform;
    }

    private static Sprite ShipSprite()
    {
        PlayerController player = PlayerController.Instance != null ? PlayerController.Instance : FindAnyObjectByType<PlayerController>();
        return player != null && player.TryGetComponent(out SpriteRenderer sr) ? sr.sprite : null;
    }

    private IEnumerator PopIn()
    {
        // Bảng chạy khi timeScale = 0 -> dùng thời gian unscaled.
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.3f;
            FitScale(Mathf.Lerp(0.85f, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.04f);
            yield return null;
        }
        FitScale(1f);
    }

    private void LateUpdate() => FitScale(1f);

    private void FitScale(float pop)
    {
        if (root == null) return;
        Rect r = ((RectTransform)transform).rect;
        if (r.width <= 0f || r.height <= 0f) return;
        float fit = Mathf.Min(r.width / Design.x, r.height / Design.y);
        root.localScale = Vector3.one * (fit * pop);
    }

    private Image Img(string name, RectTransform parent, Sprite sprite, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private TextMeshProUGUI Text(string name, RectTransform parent, string text, Vector2 pos, Vector2 size, float fontSize, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        var t = go.GetComponent<TextMeshProUGUI>();
        t.font = font;
        t.text = text;
        t.fontSize = fontSize;
        t.fontStyle = FontStyles.Bold;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        if (outlineMat != null) { t.fontSharedMaterial = outlineMat; return t; } // bảng dựng sẵn: dùng chung 1 material viền đen
        // fontMaterial tạo bản sao riêng -> viền đen không lan sang chữ khác dùng chung font.
        Material mat = t.fontMaterial;
        mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
        mat.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
        mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
        return t;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
