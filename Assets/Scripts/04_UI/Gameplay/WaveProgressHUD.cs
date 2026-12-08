using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Top HUD bar: fill shows the run EXP towards the next skill pick; "Lv.N" badge on its left end, wave count on a dark plate above.</summary>
public class WaveProgressHUD : MonoBehaviour
{
    private const float FillWidth = 1400f, FillHeight = 38f;

    [SerializeField] private Image progressFill;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private Sprite platePanel;
    private EnemySpawner spawner;
    private string lastStatus;
    private float lastProgress = -1f;
    private TextMeshProUGUI hint;
    private TextMeshProUGUI levelText;
    private string lastLevel;

    private void Start()
    {
        spawner = FindFirstObjectByType<EnemySpawner>();
        WaveTrackHUD.Create(spawner);
        var root = (RectTransform)transform;

        // Home's dark sidebar panel, turned on its side, sits behind the wave label.
        if (platePanel != null)
        {
            var plate = new GameObject("WavePlate", typeof(RectTransform)) { layer = 5 };
            var plateRect = (RectTransform)plate.transform;
            plateRect.SetParent(root, false);
            plateRect.sizeDelta = new Vector2(112f, 560f); // portrait sprite, rotated below
            plateRect.localRotation = Quaternion.Euler(0f, 0f, 90f);
            plateRect.anchoredPosition = new Vector2(0f, 124f);
            if (statusText != null) plateRect.SetSiblingIndex(statusText.transform.GetSiblingIndex());
            var plateImage = plate.AddComponent<Image>();
            plateImage.sprite = platePanel;
            plateImage.raycastTarget = false;
        }
        if (statusText != null) statusText.fontSize = 84f;

        // "Lv.N" sits on the bar's left end, like a badge over the EXP fill.
        levelText = MakeText("LevelLabel", root, new Vector2(400f, 120f), new Vector2(-770f, 100f), 96f);
        levelText.rectTransform.pivot = new Vector2(0f, 0.5f);
        levelText.alignment = TextAlignmentOptions.Left;
        levelText.outlineWidth = 0.22f;
        levelText.outlineColor = new Color32(8, 16, 46, 255);
    }

    private void Update()
    {
        if (spawner == null || spawner.WaveCount == 0) return;
        bool showHint = !spawner.IsStageComplete && Time.time < spawner.HintVisibleUntil;
        if (showHint && hint == null)
            hint = MakeText("TutorialHint", (RectTransform)transform, new Vector2(1450f, 100f), new Vector2(0f, -120f), 54f);
        if (hint != null)
        {
            if (showHint && hint.text != spawner.TutorialHint) hint.text = spawner.TutorialHint;
            if (hint.enabled != showHint) hint.enabled = showHint;
        }

        RunSkills run = RunSkills.Instance;
        float progress = run != null ? run.Exp / (float)Mathf.Max(1, run.ExpToNext) : 0f;
        if (progressFill != null && lastProgress != progress)
        {
            progressFill.rectTransform.sizeDelta = new Vector2(FillWidth * Mathf.Clamp01(progress), FillHeight);
            lastProgress = progress;
        }

        string level = $"Lv.{(run != null ? run.RunLevel : 1)}";
        if (level != lastLevel)
        {
            levelText.text = level;
            lastLevel = level;
        }

        string status = spawner.IsStageComplete
            ? "STAGE CLEAR"
            : $"Wave <color=#FFD23F>{spawner.CurrentWaveNumber}</color>/{spawner.WaveCount}";
        if (statusText != null && status != lastStatus)
        {
            statusText.text = status;
            lastStatus = status;
        }
    }

    private static TextMeshProUGUI MakeText(string objectName, RectTransform parent, Vector2 size, Vector2 position, float fontSize)
    {
        GameObject obj = new GameObject(objectName, typeof(RectTransform));
        obj.layer = 5;
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.color = Color.white;
        return text;
    }
}
