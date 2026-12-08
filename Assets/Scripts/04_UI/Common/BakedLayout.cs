using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyStrike.UI
{
    /// <summary>
    /// Bảng dựng bằng code nhưng có bản "nướng sẵn" trong scene để chỉnh trong editor:
    /// sau khi dựng, chép bố cục/màu/chữ từ bản trong scene sang bảng mới rồi xoá bản scene.
    /// shortcut: khớp theo thứ tự con + tên; object thêm mới trong scene bị bỏ qua, giá trị Refresh() đặt lại sẽ thắng.
    /// </summary>
    public static class BakedLayout
    {
        public static void Apply(Transform baked, Transform built)
        {
            if (baked == null || built == null) return;
            Copy(baked, built);
            baked.gameObject.SetActive(false);
            Object.Destroy(baked.gameObject);
        }

        private static void Copy(Transform from, Transform to)
        {
            if (from is RectTransform a && to is RectTransform b)
            {
                b.anchorMin = a.anchorMin;
                b.anchorMax = a.anchorMax;
                b.pivot = a.pivot;
                b.anchoredPosition = a.anchoredPosition;
                b.sizeDelta = a.sizeDelta;
                b.localScale = a.localScale;
                b.localRotation = a.localRotation;
            }

            Image fromImage = from.GetComponent<Image>();
            Image toImage = to.GetComponent<Image>();
            if (fromImage != null && toImage != null)
            {
                toImage.color = fromImage.color;
                toImage.preserveAspect = fromImage.preserveAspect;
                // Cùng texture = bản xem trước của sprite cắt lúc chạy: giữ sprite runtime (đúng viền 9-slice).
                if (fromImage.sprite != null && (toImage.sprite == null || fromImage.sprite.texture != toImage.sprite.texture))
                {
                    toImage.sprite = fromImage.sprite;
                    toImage.type = fromImage.type;
                }
            }

            TMP_Text fromText = from.GetComponent<TMP_Text>();
            TMP_Text toText = to.GetComponent<TMP_Text>();
            if (fromText != null && toText != null)
            {
                if (!string.IsNullOrEmpty(fromText.text)) toText.text = fromText.text;
                toText.fontSize = fromText.fontSize;
                toText.color = fromText.color;
                toText.alignment = fromText.alignment;
                toText.fontStyle = fromText.fontStyle;
            }

            int count = Mathf.Min(from.childCount, to.childCount);
            for (int i = 0; i < count; i++)
            {
                Transform childFrom = from.GetChild(i);
                Transform childTo = to.GetChild(i);
                if (childFrom.name == childTo.name)
                    Copy(childFrom, childTo);
            }
        }
    }
}
