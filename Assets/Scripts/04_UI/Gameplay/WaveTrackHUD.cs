using System.Collections.Generic;
using GalaxyStrike.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static RunSkillUI;

/// <summary>
/// Thanh tiến độ màn dọc ở mép trái: đầy dần theo <see cref="EnemySpawner.StageWaveProgress"/>,
/// có mốc cho wave mini-boss (cam, "E") và boss cuối (đỏ, "B"), số wave ở trên cùng.
/// WaveProgressHUD tạo nó; dựng bằng code, nằm dưới các bảng chọn thẻ.
/// </summary>
public sealed class WaveTrackHUD : MonoBehaviour
{
    private const float TrackHeight = 680f, TrackWidth = 14f, CenterY = 120f, LeftX = 52f;
    private static readonly Color TrackBack = new Color(0.05f, 0.07f, 0.16f, 0.85f);
    private static readonly Color TrackFill = new Color(1f, 0.82f, 0.25f, 1f);
    private static readonly Color EliteColor = new Color(1f, 0.55f, 0.15f, 1f);
    private static readonly Color BossColor = new Color(0.9f, 0.18f, 0.2f, 1f);
    private static readonly Color Cleared = new Color(0.35f, 0.35f, 0.4f, 1f);

    private EnemySpawner spawner;
    private RectTransform track;
    private RectTransform fill, pointer;
    private TextMeshProUGUI counter;
    private readonly List<(int wave, Image badge, Color color)> markers = new List<(int, Image, Color)>();
    private int builtFor = -1;
    private string lastCounter;

    public static void Create(EnemySpawner spawner)
    {
        if (spawner == null) return;
        var go = new GameObject("WaveTrackHUD", typeof(RectTransform));
        go.AddComponent<WaveTrackHUD>().Build(spawner);
    }

    private void Build(EnemySpawner owner)
    {
        spawner = owner;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0f;

        RectTransform safe = Rect(transform, "Safe");
        Anchor(safe, Vector2.zero, Vector2.one);
        safe.gameObject.AddComponent<SafeAreaFitter>();

        track = Rect(safe, "Track");
        track.anchorMin = track.anchorMax = new Vector2(0f, 0.5f);
        Place(track, new Vector2(LeftX, CenterY), new Vector2(TrackWidth, TrackHeight));
        track.gameObject.AddComponent<Image>().color = TrackBack;
        track.GetComponent<Image>().raycastTarget = false;

        fill = AddImage(track, "Fill", TrackFill).rectTransform;
        fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0.5f, 0f);
        Place(fill, Vector2.zero, new Vector2(TrackWidth, 0f));

        pointer = AddImage(track, "Pointer", Color.white).rectTransform;
        pointer.anchorMin = pointer.anchorMax = new Vector2(0.5f, 0f);
        pointer.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Place(pointer, Vector2.zero, new Vector2(24f, 24f));

        counter = Text(track, "", 34f, Color.white, "Counter");
        counter.rectTransform.anchorMin = counter.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        Place(counter.rectTransform, new Vector2(18f, 34f), new Vector2(140f, 44f));
    }

    private void Update()
    {
        if (spawner == null) { Destroy(gameObject); return; }
        int count = spawner.WaveCount;
        track.gameObject.SetActive(count > 1);
        if (count <= 1) return;
        if (builtFor != count) BuildMarkers(count);

        float progress = spawner.StageWaveProgress;
        fill.sizeDelta = new Vector2(TrackWidth, TrackHeight * progress);
        pointer.anchoredPosition = new Vector2(0f, TrackHeight * progress);

        int current = spawner.CurrentWaveNumber;
        foreach (var marker in markers)
            marker.badge.color = marker.wave < current - 1 || spawner.IsStageComplete ? Cleared : marker.color;

        string text = $"{current}/{count}";
        if (text != lastCounter) { counter.text = text; lastCounter = text; }
    }

    private void BuildMarkers(int count)
    {
        foreach (var marker in markers) Destroy(marker.badge.gameObject);
        markers.Clear();
        builtFor = count;

        for (int i = 0; i < count; i++)
        {
            if (!spawner.IsBossWave(i)) continue;
            bool final = i == count - 1;
            Color color = final ? BossColor : EliteColor;
            Image badge = AddImage(track, final ? "Boss" : "Elite", color);
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            // Mốc đặt ở giữa đoạn của wave đó.
            Place(badge.rectTransform, new Vector2(0f, TrackHeight * (i + 0.5f) / count), new Vector2(46f, 46f));
            Anchor(Text(badge.transform, final ? "B" : "E", 30f, Color.white).rectTransform, Vector2.zero, Vector2.one);
            markers.Add((i, badge, color));
        }
        pointer.SetAsLastSibling();
    }
}
